using System;
using GodotRL.Seeding;
using GodotRL.Tensors;

namespace GodotRL.NN;

/// <summary>
/// Weight initializers. They overwrite a leaf in place on any device; values are drawn on the host with
/// <see cref="Rng"/>, so every device starts from the same weights. A tensor is seen as a matrix of
/// (product of all axes but the last) rows: <c>in</c> for a linear weight <c>[in, out]</c>.
/// </summary>
public static class Init
{
    public static void Constant(Tensor t, float value)
    {
        using var w = t.OpenWrite();
        w.Values.Fill(value);
    }

    public static void Normal(Tensor t, Rng rng, float std = 1f)
    {
        using var w = t.OpenWrite();
        foreach (ref float v in w.Values) v = rng.NextGaussian() * std;
    }

    public static void Uniform(Tensor t, Rng rng, float low, float high)
    {
        using var w = t.OpenWrite();
        foreach (ref float v in w.Values) v = low + (high - low) * rng.NextFloat();
    }

    /// <summary>Uniform ±1/sqrt(fan in).</summary>
    public static void LeCunUniform(Tensor t, Rng rng)
    {
        float a = 1f / MathF.Sqrt(Fans(t).In);
        Uniform(t, rng, -a, a);
    }

    /// <summary>Glorot uniform: ±gain·sqrt(6 / (fan in + fan out)).</summary>
    public static void XavierUniform(Tensor t, Rng rng, float gain = 1f)
    {
        var (fanIn, fanOut) = Fans(t);
        float a = gain * MathF.Sqrt(6f / (fanIn + fanOut));
        Uniform(t, rng, -a, a);
    }

    /// <summary>
    /// A (semi-)orthogonal matrix times <paramref name="gain"/>: a Gaussian matrix, then modified Gram-Schmidt in double,
    /// transposed when there are fewer rows than columns. PPO's choice: √2 hidden, 0.01 policy head, 1 value head.
    /// </summary>
    public static void Orthogonal(Tensor t, Rng rng, float gain = 1f)
    {
        var (rows, cols) = Matrix(t);
        int n = Math.Max(rows, cols), m = Math.Min(rows, cols);
        var q = new double[n * m];
        for (int i = 0; i < q.Length; i++) q[i] = rng.NextGaussian();
        for (int j = 0; j < m; j++)
        {
            for (int previous = 0; previous < j; previous++)
            {
                double dot = 0;
                for (int i = 0; i < n; i++) dot += q[i * m + j] * q[i * m + previous];
                for (int i = 0; i < n; i++) q[i * m + j] -= dot * q[i * m + previous];
            }
            double norm = 0;
            for (int i = 0; i < n; i++) norm += q[i * m + j] * q[i * m + j];
            norm = Math.Sqrt(norm);
            for (int i = 0; i < n; i++) q[i * m + j] /= norm;
        }
        using var w = t.OpenWrite();
        var values = w.Values;
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
                values[r * cols + c] = (float)(gain * (rows >= cols ? q[r * m + c] : q[c * m + r]));
    }

    /// <summary>Rows = product of all axes but the last; a rank-1 tensor is one row.</summary>
    internal static (int Rows, int Cols) Matrix(Tensor t)
    {
        if (t.Rank == 0 || t.Size == 0) throw new ArgumentException("A weight needs at least one axis and one value.");
        int cols = t.Shape[^1];
        return (t.Size / cols, cols);
    }

    /// <summary>Fan in and out: (rows, cols) of the matrix view; a rank-1 tensor counts its size for both.</summary>
    internal static (int In, int Out) Fans(Tensor t) => t.Rank == 1 ? (t.Size, t.Size) : Matrix(t);
}
