using AndroidX.DocumentFile.Provider;
using LocalAgent.Core;
using LocalAgent.StateMachine;
using System.Diagnostics;
using System.Text;

namespace LocalAgent.App;

public readonly record struct SubstateKey(EnumKey Key, EnumKey Parent);

public sealed class AgentTask {

    public App App { get; }
    public Guid Id { get; } = Guid.NewGuid();
    public DateTimeOffset TimeStarted { get; } = DateTimeOffset.UtcNow;
    public Machine Machine { get; } = new(); // one StateMachine instance per task

    public AgentTaskDocumentCacher Cacher { get; }
    public AgentTaskTools Tools { get; }

    public Dictionary<EnumKey, State> States { get; } = [];
    public Dictionary<SubstateKey, SubState> SubStates { get; } = [];

    public AgentDocumentIndex Documents = new();

    /* Indicates whether document enumeration has populated the cache.
       Partial results are valid and remain usable if enumeration fails or is cancelled.
       Individual Document.Result values describe entry-level failures.
       CachedDocs does not indicate that enumeration completed successfully. */
    public bool CachedDocs { get; private set; }
    public bool CacheIncomplete { get; private set; }

    public string FullDocumentTree { get; private set; } = "";
    public string RedactedDocumentTree { get; private set; } = "";

    private const string DirectoryExtension = "directory";

    public AgentTask(App app) {

        App = app;
        Cacher = new(this);
        Tools = new(this);

        // Planning
        (State planning, EnumKey planningKey) = AddState(StatesEnum.Planning);
        AddSubState(planning, planningKey, Cycle.Idle);
        AddSubState(planning, planningKey, Cycle.AssemblingPrompt);
        AddSubState(planning, planningKey, Cycle.Generating);
        AddSubState(planning, planningKey, Cycle.Parsing);

        AddState(StatesEnum.AwaitingClarification); // optional; capped
        AddState(StatesEnum.AwaitingPlanApproval); // only if plan contains writes/deletes/network-send

        // Executing
        (State executing, EnumKey executingKey) = AddState(StatesEnum.Executing);
        AddSubState(executing, executingKey, Cycle.Idle);
        AddSubState(executing, executingKey, SubStatesEnum.SelectingStep);
        AddSubState(executing, executingKey, Cycle.AssemblingPrompt);
        AddSubState(executing, executingKey, Cycle.Generating);
        AddSubState(executing, executingKey, Cycle.Parsing);
        AddSubState(executing, executingKey, SubStatesEnum.ValidatingCall);
        AddSubState(executing, executingKey, SubStatesEnum.AwaitingApproval);
        AddSubState(executing, executingKey, SubStatesEnum.RunningTool);
        AddSubState(executing, executingKey, SubStatesEnum.Verifying);
        AddSubState(executing, executingKey, SubStatesEnum.RecordingResult);
        AddSubState(executing, executingKey, SubStatesEnum.ApplyingTable); // TABLE steps: batch approve, then loop in code

        // Replanning
        (State replanning, EnumKey replanningKey) = AddState(StatesEnum.Replanning);
        AddSubState(replanning, replanningKey, Cycle.Idle);
        AddSubState(replanning, replanningKey, Cycle.AssemblingPrompt);
        AddSubState(replanning, replanningKey, Cycle.Generating);
        AddSubState(replanning, replanningKey, Cycle.Parsing);

        // Synthesizing
        (State synthesizing, EnumKey synthesizingKey) = AddState(StatesEnum.Synthesizing);
        AddSubState(synthesizing, synthesizingKey, Cycle.Idle);
        AddSubState(synthesizing, synthesizingKey, Cycle.AssemblingPrompt);
        AddSubState(synthesizing, synthesizingKey, Cycle.Generating);
        AddSubState(synthesizing, synthesizingKey, Cycle.Parsing);

        AddState(StatesEnum.Completing); // audit log, memory file, discard context
        AddState(StatesEnum.Done);
        AddState(StatesEnum.Cancelled);
        AddState(StatesEnum.Failed);
    }

    private (State, EnumKey) AddState(StatesEnum stateEnum) {

        State state = Machine.CreateState(stateEnum);
        EnumKey stateKey = EnumKey.Create(stateEnum);
        States.Add(stateKey, state);
        return (state, stateKey);
    }

    private (SubState, SubstateKey) AddSubState<TKey>(
        State parent,
        EnumKey parentKey,
        TKey subEnum)
        where TKey : struct, Enum {

        SubState sub = parent.CreateState(subEnum);
        SubstateKey subKey = new(EnumKey.Create(subEnum), parentKey);
        SubStates.Add(subKey, sub);
        return (sub, subKey);
    }

    private void CacheDocuments() {

        CachedDocs = false;
        CacheIncomplete = false;

        try {

            Cacher.CacheEnumeratedDirectories();
        }
        catch (System.Exception ex) when (AgentTaskDocumentCacher.IsAbort(ex)) {

            CacheIncomplete = true;
            Debug.WriteLine($"Document caching aborted: {ex}");
        }

        CachedDocs = true;

        StringBuilder full = new();
        StringBuilder redact = new();

        if (CacheIncomplete)
            full.AppendLine("INCOMPLETE: this listing was cut short (cancelled or out of memory). " +
                          "Folders and files may be missing. Do not assume anything absent from it does not exist.\n");

        foreach (AgentDocument root in Documents.Roots) {

            full.AppendLine($"ID: {root.Id}");
            full.AppendLine($"ROOT: {root.Name}/");
            full.AppendLine($"STATUS: {root.Result}");

            redact.AppendLine($"ROOT: {root.Name}/");
            redact.AppendLine($"STATUS: {root.Result}");

            if (root.Result is not ToolResult.Ok || root.Document is null) {

                full.AppendLine();
                full.AppendLine("END-ROOT");
                full.AppendLine();
                continue;
            }

            var (Dirs, Files, Unknown) = EnumerateCachedDirectories(full, root);
            full.AppendLine();
            full.AppendLine("END-ROOT");
            full.AppendLine();

            redact.AppendLine($"FOLDERS: {Dirs} | FILES: {Files}");

            if (Unknown > 0)
                redact.AppendLine($"UNKOWN ITEMS: {Unknown}");

            redact.AppendLine();
        }

        FullDocumentTree = full.ToString();
        RedactedDocumentTree = redact.ToString();
    }

    private (int Dirs, int Files, int Unknown) EnumerateCachedDirectories(
        StringBuilder full,
        AgentDocument parent,
        string prefix = "") {

        if (!Documents.ChildrenByParentId.TryGetValue(parent.Id, out var childrenIds))
            return (0, 0, 0);

        int dirs = 0;
        int files = 0;
        int unknown = 0;

        for (int i = 0; i < childrenIds.Count; i++) {

            if (!Documents.DocumentById.TryGetValue(childrenIds[i], out var document))
                continue;

            bool isLast = i == childrenIds.Count - 1;

            string connector = isLast ? "└── " : "├── ";
            string childPrefix = prefix + (isLast ? "    " : "│   ");
            string fileNameExt = document.Name + '.' + document.Extension;

            if (document.Result is not ToolResult.Ok) {

                full.AppendLine($"{prefix}{connector}[ERROR: {document.Result}] {document.Name}");
                unknown++;
                continue;
            }

            if (document.Extension is not DirectoryExtension) {

                full.AppendLine($"{prefix}{connector}[FILE] {fileNameExt}");
                files++;
                continue;
            }

            if (document.Extension is DirectoryExtension) {

                full.AppendLine($"{prefix}{connector}[DIR] {document.Name}/");
                dirs++;

                var counts = EnumerateCachedDirectories(full, document, childPrefix);
                unknown += counts.Unknown;
                files += counts.Files;
                dirs += counts.Dirs;
            }
        }

        return (dirs, files, unknown);
    }
}
