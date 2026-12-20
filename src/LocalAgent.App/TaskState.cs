using LocalAgent.Core;
using LocalAgent.StateMachine;
using Machine = LocalAgent.StateMachine.StateMachine;

namespace LocalAgent.App;

public readonly record struct SubstateKey(EnumKey Key, EnumKey Parent);

public class TaskState {

    public Machine Machine { get; } = new();

    public Dictionary<EnumKey, State> States { get; } = [];
    public Dictionary<SubstateKey, State> SubStates { get; } = [];

    public TaskState() {

        States.Add(EnumKey.Create(StatesEnum.Idle), Machine.CreateState(StatesEnum.Idle));
        States.Add(EnumKey.Create(StatesEnum.Intake), Machine.CreateState(StatesEnum.Intake));
        States.Add(EnumKey.Create(StatesEnum.AwaitingClarification), Machine.CreateState(StatesEnum.AwaitingClarification));
        States.Add(EnumKey.Create(StatesEnum.AwaitingPlanApproval), Machine.CreateState(StatesEnum.AwaitingPlanApproval));
        States.Add(EnumKey.Create(StatesEnum.Replanning), Machine.CreateState(StatesEnum.Replanning));
        States.Add(EnumKey.Create(StatesEnum.Completing), Machine.CreateState(StatesEnum.Completing));

        State planning = Machine.CreateState(StatesEnum.Planning);
        State executing = Machine.CreateState(StatesEnum.Executing);
        State synthesizing = Machine.CreateState(StatesEnum.Synthesizing);
        State terminal = Machine.CreateState(StatesEnum.Terminal);
        EnumKey planningKey = EnumKey.Create(StatesEnum.Planning);
        EnumKey executingKey = EnumKey.Create(StatesEnum.Executing);
        EnumKey synthesizingKey = EnumKey.Create(StatesEnum.Synthesizing);
        EnumKey terminalKey = EnumKey.Create(StatesEnum.Terminal);

        States.Add(planningKey, planning);
        States.Add(executingKey, executing);
        States.Add(synthesizingKey, synthesizing);
        States.Add(terminalKey, terminal);

        // Planning
        SubStates.Add(new SubstateKey(EnumKey.Create(SubStatesEnum.AssemblingPrompt), planningKey), planning.CreateState(SubStatesEnum.AssemblingPrompt));
        SubStates.Add(new SubstateKey(EnumKey.Create(SubStatesEnum.Generating), planningKey), planning.CreateState(SubStatesEnum.Generating));
        SubStates.Add(new SubstateKey(EnumKey.Create(SubStatesEnum.Parsing), planningKey), planning.CreateState(SubStatesEnum.Parsing));
        SubStates.Add(new SubstateKey(EnumKey.Create(SubStatesEnum.RetryingParse), planningKey), planning.CreateState(SubStatesEnum.RetryingParse));

        // Executing
        SubStates.Add(new SubstateKey(EnumKey.Create(SubStatesEnum.SelectingStep), executingKey), executing.CreateState(SubStatesEnum.SelectingStep));
        SubStates.Add(new SubstateKey(EnumKey.Create(SubStatesEnum.AssemblingPrompt), executingKey), executing.CreateState(SubStatesEnum.AssemblingPrompt));
        SubStates.Add(new SubstateKey(EnumKey.Create(SubStatesEnum.Generating), executingKey), executing.CreateState(SubStatesEnum.Generating));
        SubStates.Add(new SubstateKey(EnumKey.Create(SubStatesEnum.Parsing), executingKey), executing.CreateState(SubStatesEnum.Parsing));
        SubStates.Add(new SubstateKey(EnumKey.Create(SubStatesEnum.ValidatingCall), executingKey), executing.CreateState(SubStatesEnum.ValidatingCall));
        SubStates.Add(new SubstateKey(EnumKey.Create(SubStatesEnum.AwaitingApproval), executingKey), executing.CreateState(SubStatesEnum.AwaitingApproval));
        SubStates.Add(new SubstateKey(EnumKey.Create(SubStatesEnum.RunningTool), executingKey), executing.CreateState(SubStatesEnum.RunningTool));
        SubStates.Add(new SubstateKey(EnumKey.Create(SubStatesEnum.Verifying), executingKey), executing.CreateState(SubStatesEnum.Verifying));
        SubStates.Add(new SubstateKey(EnumKey.Create(SubStatesEnum.RecordingResult), executingKey), executing.CreateState(SubStatesEnum.RecordingResult));
        SubStates.Add(new SubstateKey(EnumKey.Create(SubStatesEnum.ApplyingTable), executingKey), executing.CreateState(SubStatesEnum.ApplyingTable));

        // Synthesizing
        SubStates.Add(new SubstateKey(EnumKey.Create(SubStatesEnum.AssemblingPrompt), synthesizingKey), synthesizing.CreateState(SubStatesEnum.AssemblingPrompt));
        SubStates.Add(new SubstateKey(EnumKey.Create(SubStatesEnum.Generating), synthesizingKey), synthesizing.CreateState(SubStatesEnum.Generating));
        SubStates.Add(new SubstateKey(EnumKey.Create(SubStatesEnum.Parsing), synthesizingKey), synthesizing.CreateState(SubStatesEnum.Parsing));

        // Terminal
        SubStates.Add(new SubstateKey(EnumKey.Create(SubStatesEnum.Done), terminalKey), terminal.CreateState(SubStatesEnum.Done));
        SubStates.Add(new SubstateKey(EnumKey.Create(SubStatesEnum.Cancelled), terminalKey), terminal.CreateState(SubStatesEnum.Cancelled));
        SubStates.Add(new SubstateKey(EnumKey.Create(SubStatesEnum.Failed), terminalKey), terminal.CreateState(SubStatesEnum.Failed));
    }
}
