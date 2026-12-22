using LocalAgent.Core;
using LocalAgent.StateMachine;
using System.Diagnostics;
using System.Text;

namespace LocalAgent.App;

public readonly record struct SubstateKey(EnumKey Key, EnumKey Parent);

public sealed class AgentTask {

    private const string DirectoryType = "directory";

    public App App { get; }
    public Guid Id { get; } = Guid.NewGuid();
    public DateTimeOffset TimeStarted { get; } = DateTimeOffset.UtcNow;
    public Machine Machine { get; } = new(); // one StateMachine instance per task

    public AgentTaskDocumentCacher Cacher { get; }
    public AgentTaskTools Tools { get; }

    public Dictionary<EnumKey, State> States { get; } = [];
    public Dictionary<SubstateKey, SubState> SubStates { get; } = [];

    public AgentDocumentIndex Documents = new();

    public bool CachedDocs { get; private set; }
    public bool CacheIncomplete { get; private set; }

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

    public void CacheDocuments() {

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
    }

    public string GetDocumentManifest() {

        StringBuilder sb = new();

        sb.AppendLine(CacheIncomplete
            ? "FILESYSTEM|incomplete"
            : "FILESYSTEM");

        foreach (AgentDocument root in Documents.Roots) {

            AppendManifest(sb, root);
        }

        return sb.ToString();
    }

    private void AppendManifest(
        StringBuilder sb,
        AgentDocument parent) {

        string type = parent.Result is not CacheResult.Ok
            ? $"error:{parent.Result}"
            : parent.Type is DirectoryType
                ? "dir"
                : "file";

        sb.AppendLine($"{parent.Id}|{parent.Path}|{type}");

        if (parent.Result is not CacheResult.Ok ||
            parent.Type is not DirectoryType)
            return;

        if (!Documents.ChildrenByParentId.TryGetValue(parent.Id, out var children))
            return;

        foreach (int childId in children) {

            if (!Documents.DocumentById.TryGetValue(childId, out var doc))
                continue;

            AppendManifest(sb, doc);
        }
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
}
