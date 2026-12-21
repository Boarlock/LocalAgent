using LocalAgent.StateMachine;

namespace LocalAgent.App;

public static class StateMachineExtensions {

    public static (State?, SubState?) GetActiveStates(this Machine machine) {

        State? state;
        SubState? sub;

        state = machine.CurrentState;
        sub = state?.CurrentState;

        return (state, sub);
    }
}
