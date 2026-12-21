using System;
using System.Globalization;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace GodotRL.Fields;

/// <summary>Reads one field of a <typeparamref name="T"/> into its slot's floats and writes it back.</summary>
internal abstract class SlotAccessor<T>(FieldSlot slot) where T : struct
{
    public FieldSlot Slot { get; } = slot;
    public abstract void Read(in T owner, Span<float> flat);
    public abstract void Write(ref T owner, ReadOnlySpan<float> flat);

    protected static ref byte At(ref T owner, int byteOffset) =>
        ref Unsafe.AddByteOffset(ref Unsafe.As<T, byte>(ref owner), (nint)byteOffset);
}

/// <summary>The field is the kind's value type: read and written in place at its byte offset.</summary>
internal sealed class DirectAccessor<T, TValue>(FieldSlot slot, int byteOffset) : SlotAccessor<T>(slot)
    where T : struct where TValue : unmanaged
{
    readonly ValueKind<TValue> _kind = (ValueKind<TValue>)slot.Kind;

    public override void Read(in T owner, Span<float> flat) =>
        _kind.Encode(Unsafe.ReadUnaligned<TValue>(ref At(ref Unsafe.AsRef(in owner), byteOffset)), Slot, flat);

    public override void Write(ref T owner, ReadOnlySpan<float> flat) =>
        Unsafe.WriteUnaligned(ref At(ref owner, byteOffset), _kind.Decode(flat, Slot));
}

/// <summary>
/// A number field of another type than the kind's (<c>double</c> for <c>float</c>, <c>long</c> for <c>int</c>, an enum's
/// underlying integer for <c>long</c>): converted with saturation, in place at its byte offset.
/// </summary>
internal sealed class NumberAccessor<T, TField, TValue>(FieldSlot slot, int byteOffset) : SlotAccessor<T>(slot)
    where T : struct where TField : unmanaged, INumberBase<TField> where TValue : unmanaged, INumberBase<TValue>
{
    readonly ValueKind<TValue> _kind = (ValueKind<TValue>)slot.Kind;

    public override void Read(in T owner, Span<float> flat) =>
        _kind.Encode(TValue.CreateSaturating(Unsafe.ReadUnaligned<TField>(ref At(ref Unsafe.AsRef(in owner), byteOffset))), Slot, flat);

    public override void Write(ref T owner, ReadOnlySpan<float> flat) =>
        Unsafe.WriteUnaligned(ref At(ref owner, byteOffset), TField.CreateSaturating(_kind.Decode(flat, Slot)));
}

/// <summary>Through <see cref="FieldInfo"/>: correct for any layout, but it boxes. The fallback when offsets cannot be proven.</summary>
internal sealed class ReflectionAccessor<T, TValue>(FieldSlot slot, FieldInfo field) : SlotAccessor<T>(slot)
    where T : struct where TValue : unmanaged
{
    readonly ValueKind<TValue> _kind = (ValueKind<TValue>)slot.Kind;

    public override void Read(in T owner, Span<float> flat)
    {
        object value = field.GetValue(owner)!;
        TValue converted = value is TValue same ? same
            : (TValue)Convert.ChangeType(field.FieldType.IsEnum ? Convert.ToInt64(value, CultureInfo.InvariantCulture) : value,
                                         typeof(TValue), CultureInfo.InvariantCulture);
        _kind.Encode(converted, Slot, flat);
    }

    public override void Write(ref T owner, ReadOnlySpan<float> flat)
    {
        TValue value = _kind.Decode(flat, Slot);
        object boxed = owner;
        field.SetValue(boxed, field.FieldType.IsEnum ? Enum.ToObject(field.FieldType, value)
                              : field.FieldType == typeof(TValue) ? value
                              : Convert.ChangeType(value, field.FieldType, CultureInfo.InvariantCulture));
        owner = (T)boxed;
    }
}

/// <summary>Builds accessors when a schema is built: the byte offset of each field is found and proven, else reflection.</summary>
internal static class SlotAccessors
{
    const byte Marker = 0x5A;
    const byte Proof = 0x3C;

    /// <summary>An in-place accessor when the field's byte offset is found and verified both ways.</summary>
    public static bool TryFast<T>(FieldInfo field, FieldSlot slot, out SlotAccessor<T>? accessor) where T : struct
    {
        accessor = null;
        var valueType = slot.Kind.ValueType;
        var storage = field.FieldType.IsEnum ? Enum.GetUnderlyingType(field.FieldType) : field.FieldType;
        bool direct = storage == valueType;
        bool number = IsNumber(storage) && IsNumber(valueType);
        if (!direct && !number) return false;

        int offset = (int)Generic(nameof(OffsetOf), typeof(T), field.FieldType).Invoke(null, [field])!;
        if (offset < 0) return false;
        var type = direct
            ? typeof(DirectAccessor<,>).MakeGenericType(typeof(T), valueType)
            : typeof(NumberAccessor<,,>).MakeGenericType(typeof(T), storage, valueType);
        accessor = (SlotAccessor<T>)Activator.CreateInstance(type, slot, offset)!;
        return true;
    }

    public static SlotAccessor<T> Reflection<T>(FieldInfo field, FieldSlot slot) where T : struct =>
        (SlotAccessor<T>)Activator.CreateInstance(typeof(ReflectionAccessor<,>).MakeGenericType(typeof(T), slot.Kind.ValueType), slot, field)!;

    static bool IsNumber(Type t) =>
        t.IsPrimitive && t != typeof(bool) && t != typeof(char) && t != typeof(nint) && t != typeof(nuint);

    static MethodInfo Generic(string name, params Type[] args) =>
        typeof(SlotAccessors).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)!.MakeGenericMethod(args);

    /// <summary>
    /// Writes a marker (every byte <c>0x5A</c>) into a zeroed <typeparamref name="T"/> through reflection and finds it;
    /// then proves the offset with a second pattern, written through the offset and read by reflection and the other
    /// way round. −1 when any step fails.
    /// </summary>
    static int OffsetOf<T, TField>(FieldInfo field) where T : struct where TField : unmanaged
    {
        try
        {
            T marked = WithReflection<T, TField>(field, Filled<TField>(Marker));
            var bytes = BytesOf(ref marked);
            Span<byte> pattern = stackalloc byte[Unsafe.SizeOf<TField>()];
            pattern.Fill(Marker);
            int at = bytes.IndexOf(pattern);
            if (at < 0 || bytes.LastIndexOf(pattern) != at) return -1;
            for (int i = 0; i < bytes.Length; i++)
                if (bytes[i] != 0 && (i < at || i >= at + pattern.Length)) return -1;

            TField proof = Filled<TField>(Proof);
            T viaOffset = default;
            Unsafe.WriteUnaligned(ref Unsafe.AddByteOffset(ref Unsafe.As<T, byte>(ref viaOffset), (nint)at), proof);
            if (!BytesOf(ref proof).SequenceEqual(BytesOf(ref Unbox<TField>(field.GetValue(viaOffset)!)))) return -1;

            T viaReflection = WithReflection<T, TField>(field, proof);
            TField read = Unsafe.ReadUnaligned<TField>(ref Unsafe.AddByteOffset(ref Unsafe.As<T, byte>(ref viaReflection), (nint)at));
            return BytesOf(ref read).SequenceEqual(BytesOf(ref proof)) ? at : -1;
        }
        catch (Exception e) when (e is ArgumentException or InvalidCastException or NotSupportedException or FieldAccessException)
        {
            return -1;
        }
    }

    static T WithReflection<T, TField>(FieldInfo field, TField value) where T : struct where TField : unmanaged
    {
        object boxed = default(T);
        field.SetValue(boxed, value);
        return (T)boxed;
    }

    static ref TField Unbox<TField>(object boxed) where TField : unmanaged => ref Unsafe.Unbox<TField>(boxed);

    static TField Filled<TField>(byte b) where TField : unmanaged
    {
        TField value = default;
        BytesOf(ref value).Fill(b);
        return value;
    }

    static Span<byte> BytesOf<TAny>(ref TAny value) =>
        MemoryMarshal.CreateSpan(ref Unsafe.As<TAny, byte>(ref value), Unsafe.SizeOf<TAny>());
}
