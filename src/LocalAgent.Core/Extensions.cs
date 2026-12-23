using LocalAgent.Core;
using LocalAgent.StateMachine;

namespace Core;

public static class EnumExtensions {

    public static EnumKey Key(this StatesEnum value)
        => EnumKey.Create(value);

    public static EnumKey Key(this SubStatesEnum value)
        => EnumKey.Create(value);

    public static EnumKey Key(this CycleEnum value)
        => EnumKey.Create(value);
}
