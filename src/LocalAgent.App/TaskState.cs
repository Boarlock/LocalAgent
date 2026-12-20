using LocalAgent.Core;
using LocalAgent.StateMachine;
using Machine = LocalAgent.StateMachine.StateMachine;

namespace LocalAgent.App;

public readonly record struct SubstateKey(EnumKey Key, State Parent);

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

        States.Add(EnumKey.Create(StatesEnum.Planning), planning);
        States.Add(EnumKey.Create(StatesEnum.Executing), executing);
        States.Add(EnumKey.Create(StatesEnum.Synthesizing), synthesizing);
        States.Add(EnumKey.Create(StatesEnum.Terminal), terminal);

        // Planning
        SubStates.Add(new SubstateKey(EnumKey.Create(SubStatesEnum.AssemblingPrompt), planning), planning.CreateState(SubStatesEnum.AssemblingPrompt));
        SubStates.Add(new SubstateKey(EnumKey.Create(SubStatesEnum.Generating), planning), planning.CreateState(SubStatesEnum.Generating));
        SubStates.Add(new SubstateKey(EnumKey.Create(SubStatesEnum.Parsing), planning), planning.CreateState(SubStatesEnum.Parsing));
        SubStates.Add(new SubstateKey(EnumKey.Create(SubStatesEnum.RetryingParse), planning), planning.CreateState(SubStatesEnum.RetryingParse));

        // Executing
        SubStates.Add(new SubstateKey(EnumKey.Create(SubStatesEnum.SelectingStep), executing), executing.CreateState(SubStatesEnum.SelectingStep));
        SubStates.Add(new SubstateKey(EnumKey.Create(SubStatesEnum.AssemblingPrompt), executing), executing.CreateState(SubStatesEnum.AssemblingPrompt));
        SubStates.Add(new SubstateKey(EnumKey.Create(SubStatesEnum.Generating), executing), executing.CreateState(SubStatesEnum.Generating));
        SubStates.Add(new SubstateKey(EnumKey.Create(SubStatesEnum.Parsing), executing), executing.CreateState(SubStatesEnum.Parsing));
        SubStates.Add(new SubstateKey(EnumKey.Create(SubStatesEnum.ValidatingCall), executing), executing.CreateState(SubStatesEnum.ValidatingCall));
        SubStates.Add(new SubstateKey(EnumKey.Create(SubStatesEnum.AwaitingApproval), executing), executing.CreateState(SubStatesEnum.AwaitingApproval));
        SubStates.Add(new SubstateKey(EnumKey.Create(SubStatesEnum.RunningTool), executing), executing.CreateState(SubStatesEnum.RunningTool));
        SubStates.Add(new SubstateKey(EnumKey.Create(SubStatesEnum.Verifying), executing), executing.CreateState(SubStatesEnum.Verifying));
        SubStates.Add(new SubstateKey(EnumKey.Create(SubStatesEnum.RecordingResult), executing), executing.CreateState(SubStatesEnum.RecordingResult));
        SubStates.Add(new SubstateKey(EnumKey.Create(SubStatesEnum.ApplyingTable), executing), executing.CreateState(SubStatesEnum.ApplyingTable));

        // Synthesizing
        SubStates.Add(new SubstateKey(EnumKey.Create(SubStatesEnum.AssemblingPrompt), synthesizing), synthesizing.CreateState(SubStatesEnum.AssemblingPrompt));
        SubStates.Add(new SubstateKey(EnumKey.Create(SubStatesEnum.Generating), synthesizing), synthesizing.CreateState(SubStatesEnum.Generating));
        SubStates.Add(new SubstateKey(EnumKey.Create(SubStatesEnum.Parsing), synthesizing), synthesizing.CreateState(SubStatesEnum.Parsing));

        // Terminal
        SubStates.Add(new SubstateKey(EnumKey.Create(SubStatesEnum.Done), terminal), terminal.CreateState(SubStatesEnum.Done));
        SubStates.Add(new SubstateKey(EnumKey.Create(SubStatesEnum.Cancelled), terminal), terminal.CreateState(SubStatesEnum.Cancelled));
        SubStates.Add(new SubstateKey(EnumKey.Create(SubStatesEnum.Failed), terminal), terminal.CreateState(SubStatesEnum.Failed));
    }
}
