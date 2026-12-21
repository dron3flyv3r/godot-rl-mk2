using System;
using System.Collections.Generic;
using GodotRL.Tensors;

namespace GodotRL.Testing;

/// <summary>Reference cases of the convolution and memory-cell ops, in double precision from their definitions.</summary>
internal sealed class ConvAndCellOpCases : IBuiltinOpCases
{
    /// <summary>Same padding, a stride of 2 down and 1 across, a 3×2 window: every border case of the window walk.</summary>
    static readonly ConvGeometry Conv = ConvGeometry.Conv(4, 5, 2, 3, 2, 2, 1, 3, ConvPadding.Same);
    /// <summary>Overlapping windows, so a cell can be the maximum of two of them.</summary>
    static readonly ConvGeometry Pool = ConvGeometry.Pool(4, 4, 2, 2, 2, 1, 1);
    const int Batch = 2, Rows = 3, Units = 2;

    public IEnumerable<OpCase> Cases() =>
    [
        new(Ops.Conv2D, [[Batch, 4, 5, 2], [3, 2, 2, 3], [3]], [InputDomain.Smooth, InputDomain.Smooth, InputDomain.Smooth],
            t => t[0].Conv2D(t[1], t[2], Conv), x => ConvReference(x[0], x[1], x[2], Conv)),
        new(Ops.MaxPool2D, [[Batch, 4, 4, 2]], [InputDomain.Grid], t => t[0].MaxPool2D(Pool), x => PoolReference(x[0], Pool)),
        new(Ops.LstmCell, [[Rows, 4 * Units], [Rows, Units]], [InputDomain.Smooth, InputDomain.Smooth],
            t => Tensor.LstmCell(t[0], t[1]), x => LstmReference(x[0], x[1])),
        new(Ops.GruCell, [[Rows, 6 * Units], [Rows, Units]], [InputDomain.Smooth, InputDomain.Smooth],
            t => Tensor.GruCell(t[0], t[1]), x => GruReference(x[0], x[1])),
    ];

    static double[] ConvReference(float[] x, float[] w, float[] b, ConvGeometry g)
    {
        var o = new double[Batch * g.OutputSize];
        int at = 0;
        for (int n = 0; n < Batch; n++)
            for (int oy = 0; oy < g.OutHeight; oy++)
                for (int ox = 0; ox < g.OutWidth; ox++)
                    for (int f = 0; f < g.Filters; f++)
                    {
                        double sum = b[f];
                        for (int ky = 0; ky < g.KernelHeight; ky++)
                            for (int kx = 0; kx < g.KernelWidth; kx++)
                            {
                                int y = oy * g.StrideHeight - g.PadTop + ky, xx = ox * g.StrideWidth - g.PadLeft + kx;
                                if (y < 0 || y >= g.InHeight || xx < 0 || xx >= g.InWidth) continue;
                                for (int c = 0; c < g.Channels; c++)
                                    sum += (double)x[((n * g.InHeight + y) * g.InWidth + xx) * g.Channels + c]
                                           * w[((ky * g.KernelWidth + kx) * g.Channels + c) * g.Filters + f];
                            }
                        o[at++] = sum;
                    }
        return o;
    }

    static double[] PoolReference(float[] x, ConvGeometry g)
    {
        var o = new double[Batch * g.OutputSize];
        int at = 0;
        for (int n = 0; n < Batch; n++)
            for (int oy = 0; oy < g.OutHeight; oy++)
                for (int ox = 0; ox < g.OutWidth; ox++)
                    for (int c = 0; c < g.Channels; c++)
                    {
                        double max = double.NegativeInfinity;
                        for (int ky = 0; ky < g.KernelHeight; ky++)
                            for (int kx = 0; kx < g.KernelWidth; kx++)
                                max = Math.Max(max, x[((n * g.InHeight + oy * g.StrideHeight + ky) * g.InWidth + ox * g.StrideWidth + kx) * g.Channels + c]);
                        o[at++] = max;
                    }
        return o;
    }

    static double[] LstmReference(float[] gates, float[] cell)
    {
        var o = new double[Rows * 2 * Units];
        for (int r = 0; r < Rows; r++)
            for (int j = 0; j < Units; j++)
            {
                double Gate(int k) => gates[r * 4 * Units + k * Units + j];
                double next = Sigmoid(Gate(1)) * cell[r * Units + j] + Sigmoid(Gate(0)) * Math.Tanh(Gate(2));
                o[r * 2 * Units + j] = Sigmoid(Gate(3)) * Math.Tanh(next);
                o[r * 2 * Units + Units + j] = next;
            }
        return o;
    }

    static double[] GruReference(float[] gates, float[] hidden)
    {
        var o = new double[Rows * Units];
        for (int r = 0; r < Rows; r++)
            for (int j = 0; j < Units; j++)
            {
                double Gate(int k) => gates[r * 6 * Units + k * Units + j];
                double reset = Sigmoid(Gate(0) + Gate(3)), z = Sigmoid(Gate(1) + Gate(4));
                double n = Math.Tanh(Gate(2) + reset * Gate(5));
                o[r * Units + j] = n + z * (hidden[r * Units + j] - n);
            }
        return o;
    }

    static double Sigmoid(double x) => 1.0 / (1.0 + Math.Exp(-x));
}
