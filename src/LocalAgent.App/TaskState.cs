using LocalAgent.Core;
using LocalAgent.StateMachine;
using Machine = LocalAgent.StateMachine.StateMachine;

namespace LocalAgent.App;

public class TaskState {

    public Machine Machine { get; } = new();
    public State[] States { get; } = new State[10];
    public SubState[] SubStates { get; } = new SubState[19];

    public TaskState() {

        States[0] = Machine.CreateState(StatesEnum.Idle);
        States[1] = Machine.CreateState(StatesEnum.Intake);
        States[2] = Machine.CreateState(StatesEnum.Planning);
        States[3] = Machine.CreateState(StatesEnum.AwaitingClarification);
        States[4] = Machine.CreateState(StatesEnum.AwaitingPlanApproval);
        States[5] = Machine.CreateState(StatesEnum.Executing);
        States[6] = Machine.CreateState(StatesEnum.Replanning);
        States[7] = Machine.CreateState(StatesEnum.Synthesizing);
        States[8] = Machine.CreateState(StatesEnum.Completing);
        States[9] = Machine.CreateState(StatesEnum.Terminal);

        // Planning
        SubStates[0] = States[2].CreateState(SubStatesEnum.AssemblingPrompt);
        SubStates[1] = States[2].CreateState(SubStatesEnum.Generating);
        SubStates[2] = States[2].CreateState(SubStatesEnum.Parsing);
        SubStates[3] = States[2].CreateState(SubStatesEnum.RetryingParse);

        // Executing
        SubStates[4] = States[5].CreateState(SubStatesEnum.SelectingStep);
        SubStates[5] = States[5].CreateState(SubStatesEnum.AssemblingPrompt);
        SubStates[6] = States[5].CreateState(SubStatesEnum.Generating);
        SubStates[7] = States[5].CreateState(SubStatesEnum.Parsing);
        SubStates[8] = States[5].CreateState(SubStatesEnum.ValidatingCall);
        SubStates[9] = States[5].CreateState(SubStatesEnum.AwaitingApproval);
        SubStates[10] = States[5].CreateState(SubStatesEnum.RunningTool);
        SubStates[11] = States[5].CreateState(SubStatesEnum.Verifying);
        SubStates[12] = States[5].CreateState(SubStatesEnum.RecordingResult);
        SubStates[13] = States[5].CreateState(SubStatesEnum.ApplyingTable);

        // Synthesizing
        SubStates[14] = States[7].CreateState(SubStatesEnum.AssemblingPrompt);
        SubStates[15] = States[7].CreateState(SubStatesEnum.Generating);
        SubStates[16] = States[7].CreateState(SubStatesEnum.Parsing);

        // Terminal
        SubStates[17] = States[9].CreateState(SubStatesEnum.Done);
        SubStates[18] = States[9].CreateState(SubStatesEnum.Cancelled);
        SubStates[19] = States[9].CreateState(SubStatesEnum.Failed);
    }
}
