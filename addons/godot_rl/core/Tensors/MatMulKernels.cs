using System;
using GodotRL.Devices;

namespace GodotRL.Tensors;

/// <summary>
/// Matrix products. Output rows are independent and every value is summed in the same order whatever the thread count and
/// the path, so results are bit-identical for any number of threads (not across CPUs with another vector width).
/// </summary>
internal static class MatMulKernels
{
    /// <summary>C[M,N] = A[M,K] · B[K,N]</summary>
    public static void MatMul(float[] a, float[] b, float[] c, int m, int k, int n) => Multiply(a, b, c, m, k, n, transA: false);

    /// <summary>C[M,N] = A[K,M]ᵀ · B[K,N]</summary>
    public static void MatMulTransA(float[] a, float[] b, float[] c, int m, int k, int n) => Multiply(a, b, c, m, k, n, transA: true);

    /// <summary>C[M,N] = A[M,K] · B[N,K]ᵀ</summary>
    public static void MatMulTransB(float[] a, float[] b, float[] c, int m, int k, int n) =>
        CpuThreads.For(m, RowBlock(k, n), (long)m * k * n, new TransposedProduct(a, b, c, k, n));

    static void Multiply(float[] a, float[] b, float[] c, int m, int k, int n, bool transA)
    {
        if (PackedProduct.Pays(m, k, n)) PackedProduct.Multiply(a, b, c, m, k, n, transA);
        else CpuThreads.For(m, RowBlock(k, n), (long)m * k * n, new PlainProduct(a, b, c, m, k, n, transA));
    }

    /// <summary>Multiply-adds worth asking for the next block of rows.</summary>
    const int BlockWork = 1 << 17;

    /// <summary>Rows a thread takes at a time, in whole register blocks.</summary>
    static int RowBlock(int k, int n) =>
        (int)Math.Clamp(BlockWork / Math.Max(1, (long)k * n * MicroKernel.Rows), 2, 1 << 16) * MicroKernel.Rows;
}
