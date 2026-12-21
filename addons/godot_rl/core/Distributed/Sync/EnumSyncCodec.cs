using System;
using System.Runtime.CompilerServices;
using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Sync;

/// <summary>Carries an enum value ("which side learns") as its underlying integer, widened to 64 bits.</summary>
public sealed class EnumSyncCodec<TEnum> : ISyncCodec<TEnum> where TEnum : struct, Enum
{
    public static readonly EnumSyncCodec<TEnum> Instance = new();

    EnumSyncCodec() { }

    public void Write(WireBuffer buffer, TEnum value)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        buffer.WriteI64(Widen(value));
    }

    public TEnum Read(ref WireReader reader) => Narrow(reader.ReadI64());

    static long Widen(TEnum value) => Unsafe.SizeOf<TEnum>() switch
    {
        1 => Unsafe.As<TEnum, byte>(ref value),
        2 => Unsafe.As<TEnum, short>(ref value),
        4 => Unsafe.As<TEnum, int>(ref value),
        _ => Unsafe.As<TEnum, long>(ref value),
    };

    static TEnum Narrow(long wide)
    {
        switch (Unsafe.SizeOf<TEnum>())
        {
            case 1:
                byte b = unchecked((byte)wide);
                return Unsafe.As<byte, TEnum>(ref b);
            case 2:
                short s = unchecked((short)wide);
                return Unsafe.As<short, TEnum>(ref s);
            case 4:
                int i = unchecked((int)wide);
                return Unsafe.As<int, TEnum>(ref i);
            default:
                return Unsafe.As<long, TEnum>(ref wide);
        }
    }
}
