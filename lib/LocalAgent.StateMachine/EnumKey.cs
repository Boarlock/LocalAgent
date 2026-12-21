using System.Runtime.CompilerServices;

namespace LocalAgent.StateMachine;

public readonly record struct EnumKey(
    RuntimeTypeHandle TypeHandle,
    ulong Value) {

    public static EnumKey Create<TEnum>(TEnum value)
        where TEnum : struct, Enum {

        // Unsafe.As converts the enum to its underlying integral type with zero boxing
        ulong rawValue = Unsafe.SizeOf<TEnum>() switch {

            1 => Unsafe.As<TEnum, byte>(ref value),
            2 => Unsafe.As<TEnum, ushort>(ref value),
            4 => Unsafe.As<TEnum, uint>(ref value),
            8 => Unsafe.As<TEnum, ulong>(ref value),
            _ => throw new NotSupportedException()
        };

        return new EnumKey(typeof(TEnum).TypeHandle, rawValue);
    }
}
