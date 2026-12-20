using LocalAgent.Core;
using LocalAgent.StateMachine;
using Machine = LocalAgent.StateMachine.StateMachine;
using Uri = Android.Net.Uri;

namespace LocalAgent.App;

public readonly record struct SubstateKey(EnumKey Key, EnumKey Parent);

public class TaskState {

    public Guid Id { get; } = Guid.NewGuid();
    public DateTimeOffset TimeStarted { get; } = DateTimeOffset.UtcNow;
    public Machine Machine { get; } = new(); // one StateMachine instance per task; owns TaskState

    public Dictionary<EnumKey, State> States { get; } = [];
    public Dictionary<SubstateKey, SubState> SubStates { get; } = [];

    public static List<Uri> AllowedDirectories
        => App.Perms.UpdatedUris();

    public TaskState() {

        // Planning
        State planning = AddState(StatesEnum.Planning);
        EnumKey planningKey = EnumKey.Create(StatesEnum.Planning);
        AddSubState(planning, planningKey, Cycle.Idle);
        AddSubState(planning, planningKey, Cycle.AssemblingPrompt);
        AddSubState(planning, planningKey, Cycle.Generating);
        AddSubState(planning, planningKey, Cycle.Parsing);

        AddState(StatesEnum.AwaitingClarification); // optional; capped
        AddState(StatesEnum.AwaitingPlanApproval); // only if plan contains writes/deletes/network-send

        // Executing
        State executing = AddState(StatesEnum.Executing);
        EnumKey executingKey = EnumKey.Create(StatesEnum.Executing);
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
        State replanning = AddState(StatesEnum.Planning);
        EnumKey replanningKey = EnumKey.Create(StatesEnum.Planning);
        AddSubState(replanning, replanningKey, Cycle.Idle);
        AddSubState(replanning, replanningKey, Cycle.AssemblingPrompt);
        AddSubState(replanning, replanningKey, Cycle.Generating);
        AddSubState(replanning, replanningKey, Cycle.Parsing);

        // Synthesizing
        State synthesizing = AddState(StatesEnum.Planning);
        EnumKey synthesizingKey = EnumKey.Create(StatesEnum.Planning);
        AddSubState(synthesizing, synthesizingKey, Cycle.Idle);
        AddSubState(synthesizing, synthesizingKey, Cycle.AssemblingPrompt);
        AddSubState(synthesizing, synthesizingKey, Cycle.Generating);
        AddSubState(synthesizing, synthesizingKey, Cycle.Parsing);

        AddState(StatesEnum.Completing); // audit log, memory file, discard context
        AddState(StatesEnum.Done);
        AddState(StatesEnum.Cancelled);
        AddState(StatesEnum.Failed);
    }

    private State AddState(StatesEnum stateEnum) {

        State s = Machine.CreateState(stateEnum);
        States.Add(EnumKey.Create(stateEnum), s);
        return s;
    }

    private void AddSubState<TKey>(
        State parent,
        EnumKey parentKey,
        TKey subEnum)
        where TKey : struct, Enum
            => SubStates.Add(new SubstateKey(EnumKey.Create(subEnum), parentKey), parent.CreateState(subEnum));
    
}
