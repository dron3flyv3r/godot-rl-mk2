using System;

namespace GodotRL.Testing;

/// <summary>A comparison tolerance: <c>|a - b| &lt;= Absolute + Relative · |b|</c>.</summary>
public readonly record struct Tolerance(float Absolute, float Relative)
{
    /// <summary>C# training graph vs C# inference kernels, and C# vs GDScript.</summary>
    public static Tolerance Inference => new(1e-5f, 1e-5f);
    /// <summary>Export verify and traced graphs.</summary>
    public static Tolerance Export => new(1e-4f, 1e-4f);
    /// <summary>Gradients by finite differences.</summary>
    public static Tolerance Gradient => new(1e-3f, 1e-2f);
    /// <summary>Sampled statistics (means and variances over many draws).</summary>
    public static Tolerance Statistical => new(2e-2f, 5e-2f);

    public bool Close(float a, float b) => MathF.Abs(a - b) <= Absolute + Relative * MathF.Abs(b);

    /// <summary>Index of the first element out of tolerance, or -1.</summary>
    public int FirstMismatch(ReadOnlySpan<float> actual, ReadOnlySpan<float> expected)
    {
        if (actual.Length != expected.Length) return 0;
        for (int i = 0; i < actual.Length; i++)
            if (!Close(actual[i], expected[i]) && !(float.IsNaN(actual[i]) && float.IsNaN(expected[i]))) return i;
        return -1;
    }
}
