using AndroidX.DocumentFile.Provider;
using LocalAgent.Core;
using LocalAgent.StateMachine;
using System.Diagnostics;
using System.Text;
using Machine = LocalAgent.StateMachine.StateMachine;

namespace LocalAgent.App;

public readonly record struct SubstateKey(EnumKey Key, EnumKey Parent);

public class TaskState {

    public Guid Id { get; } = Guid.NewGuid();
    public DateTimeOffset TimeStarted { get; } = DateTimeOffset.UtcNow;
    public Machine Machine { get; } = new(); // one StateMachine instance per task
    public ModelTools Tools { get; }

    public Dictionary<EnumKey, State> States { get; } = [];
    public Dictionary<SubstateKey, SubState> SubStates { get; } = [];

    public List<Document> RootResults { get; } = []; // Shows whether the root dir was able to be accessed at all
    public Dictionary<DocumentFile, List<Document>> Documents { get; } = []; // Main document heirarchy
    public Dictionary<string, Document> DocumentPaths { get; } = []; // Used for tool calls

    /* Indicates whether document enumeration has populated the cache.
       Partial results are valid and remain usable if enumeration fails or is cancelled.
       Individual Document.Result values describe entry-level failures.
       CachedDocs does not indicate that enumeration completed successfully. */
    public bool CachedDocs { get; private set; }

    public string DocumentTree { get; private set; } = "";

    public TaskState() {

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

    private void AddSubState<TKey>(
        State parent,
        EnumKey parentKey,
        TKey subEnum)
        where TKey : struct, Enum
            => SubStates.Add(new SubstateKey(EnumKey.Create(subEnum), parentKey), parent.CreateState(subEnum));

    public void CacheDocuments() {

        try {

            CachedDocs = false;
            Tools.CacheEnumeratedDirectories();
        }
        catch (System.OutOfMemoryException ex) {

            Debug.WriteLine($"Out Of Memory, {ex}");
        }
        catch (System.OperationCanceledException ex) {

            Debug.WriteLine($"Operation Cancelled, {ex}");
        }
        catch (Android.OS.OperationCanceledException ex) {

            Debug.WriteLine($"Operation Cancelled, {ex}");
        }

        CachedDocs = true;

        StringBuilder sb = new();

        foreach (Document root in RootResults) {

            sb.AppendLine($"ROOT: {root.Name}/");
            sb.AppendLine($"STATUS: {root.Result}");

            if (root.Result is not ToolResult.Ok || root.Directory is null) {

                sb.AppendLine();
                sb.AppendLine("END-ROOT");
                sb.AppendLine();
                continue;
            }

            EnumerateCachedDirectories(sb, root.Directory!);
            sb.AppendLine();
            sb.AppendLine("END-ROOT");
            sb.AppendLine();
        }

        DocumentTree = sb.ToString();
    }

    private void EnumerateCachedDirectories(
        StringBuilder sb,
        DocumentFile directory,
        string prefix = "") {

        if (!Documents.TryGetValue(directory, out var contents))
            return;

        for (int i = 0; i < contents.Count; i++) {

            Document document = contents[i];
            bool isLast = i == contents.Count - 1;

            string connector = isLast ? "└── " : "├── ";
            string childPrefix = prefix + (isLast ? "    " : "│   ");

            if (document.Result is not ToolResult.Ok) {

                sb.AppendLine($"{prefix}{connector}[ERROR: {document.Result}] {document.Name}");
                continue;
            }

            if (document.IsDirectory is DirectoryStatus.False) {

                sb.AppendLine($"{prefix}{connector}[FILE] {document.Name}");
                continue;
            }

            if (document.IsDirectory is DirectoryStatus.True) {

                sb.AppendLine($"{prefix}{connector}[DIR] {document.Name}/");

                if (document.Directory is not null)
                    EnumerateCachedDirectories(sb, document.Directory, childPrefix);
            }
        }
    }
}
