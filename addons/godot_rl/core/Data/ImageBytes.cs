using System;
using System.Numerics;

namespace GodotRL.Data;

/// <summary>
/// Image values as bytes: a value from 0 to 1 becomes the nearest of 256 steps, and byte <c>i</c> becomes exactly
/// <c>i / 255f</c>. A picture Godot converted from bytes to floats therefore comes back with equal bits.
/// </summary>
internal static class ImageBytes
{
    const float Steps = 255f;
    /// <summary>Half a step beyond 0 and 1 still rounds to them: room for float error, not for another scale.</summary>
    const float Lowest = -0.5f / Steps, Highest = 1f + 0.5f / Steps;

    static readonly float[] Values = BuildValues();

    /// <summary>False when a value is not from 0 to 1 (<see cref="IsImageValue"/>); the bytes are then unusable.</summary>
    public static bool TryEncode(ReadOnlySpan<float> values, Span<byte> bytes)
    {
        int i = 0, width = Vector<float>.Count;
        bytes = bytes[..values.Length];
        Vector<float> lowest = new(Lowest), highest = new(Highest), steps = new(Steps), half = new(0.5f);
        for (; i <= values.Length - 4 * width; i += 4 * width)
        {
            var a = new Vector<float>(values[i..]);
            var b = new Vector<float>(values[(i + width)..]);
            var c = new Vector<float>(values[(i + 2 * width)..]);
            var d = new Vector<float>(values[(i + 3 * width)..]);
            var inside = Inside(a) & Inside(b) & Inside(c) & Inside(d);
            if (!Vector.EqualsAll(inside, Vector<int>.AllBitsSet)) return false;
            Vector.Narrow(Vector.Narrow(Step(a), Step(b)), Vector.Narrow(Step(c), Step(d))).CopyTo(bytes[i..]);
        }
        for (; i < values.Length; i++)
        {
            if (!IsImageValue(values[i])) return false;
            bytes[i] = (byte)Math.Clamp(values[i] * Steps + 0.5f, 0f, Steps);
        }
        return true;

        Vector<int> Inside(Vector<float> v) => Vector.GreaterThanOrEqual(v, lowest) & Vector.LessThanOrEqual(v, highest);
        Vector<uint> Step(Vector<float> v) =>
            Vector.AsVectorUInt32(Vector.ConvertToInt32(Vector.Min(Vector.Max(v * steps + half, Vector<float>.Zero), steps)));
    }

    public static void Decode(ReadOnlySpan<byte> bytes, Span<float> values)
    {
        int i = 0, width = Vector<float>.Count;
        values = values[..bytes.Length];
        var steps = new Vector<float>(Steps);
        for (; i <= bytes.Length - 4 * width; i += 4 * width)
        {
            Vector.Widen(new Vector<byte>(bytes[i..]), out var low, out var high);
            Vector.Widen(low, out var a, out var b);
            Vector.Widen(high, out var c, out var d);
            Value(a).CopyTo(values[i..]);
            Value(b).CopyTo(values[(i + width)..]);
            Value(c).CopyTo(values[(i + 2 * width)..]);
            Value(d).CopyTo(values[(i + 3 * width)..]);
        }
        for (; i < bytes.Length; i++) values[i] = Values[bytes[i]];

        Vector<float> Value(Vector<uint> step) => Vector.ConvertToSingle(Vector.AsVectorInt32(step)) / steps;
    }

    /// <summary>Whether every value is from 0 to 1 (<see cref="IsImageValue"/>).</summary>
    public static bool AreImageValues(ReadOnlySpan<float> values)
    {
        int i = 0, width = Vector<float>.Count;
        Vector<float> lowest = new(Lowest), highest = new(Highest);
        for (; i <= values.Length - 4 * width; i += 4 * width)
        {
            var inside = Inside(values[i..]) & Inside(values[(i + width)..]) & Inside(values[(i + 2 * width)..]) & Inside(values[(i + 3 * width)..]);
            if (!Vector.EqualsAll(inside, Vector<int>.AllBitsSet)) return false;
        }
        for (; i < values.Length; i++)
            if (!IsImageValue(values[i])) return false;
        return true;

        Vector<int> Inside(ReadOnlySpan<float> at)
        {
            var v = new Vector<float>(at);
            return Vector.GreaterThanOrEqual(v, lowest) & Vector.LessThanOrEqual(v, highest);
        }
    }

    public static bool IsImageValue(float value) => value >= Lowest && value <= Highest;

    static float[] BuildValues()
    {
        var values = new float[256];
        for (int i = 0; i < values.Length; i++) values[i] = i / Steps;
        return values;
    }
}
