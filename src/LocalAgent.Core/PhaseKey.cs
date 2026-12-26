using LocalAgent.StateMachine;

namespace LocalAgent.Core;

public record PhaseKey(EnumKey? State, EnumKey? SubState);
