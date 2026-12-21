using System;
using GodotRL.Tensors;

namespace GodotRL.Devices;

/// <summary>
/// The LSTM and GRU cells on the CPU, one loop per row: the arithmetic of their tensor-op composites in the same order,
/// and the backward pass from the saved pre-activations without keeping any activation.
/// </summary>
public sealed partial class CpuDevice : IFusedLstm, IFusedGru
{
    public Tensor LstmCell(Tensor gates, Tensor c)
    {
        ArgumentNullException.ThrowIfNull(gates);
        ArgumentNullException.ThrowIfNull(c);
        int rows = c.SizeOf(0), units = c.SizeOf(1);
        var o = Tensor.NewStorage(this, rows * 2 * units);
        float[] gd = A(StorageOf(gates)), cd = A(StorageOf(c)), od = A(o);
        for (int r = 0; r < rows; r++)
        {
            int g0 = r * 4 * units, c0 = r * units, o0 = r * 2 * units;
            for (int j = 0; j < units; j++)
            {
                var (i, f, g, gate) = LstmGates(gd, g0, units, j);
                float next = f * cd[c0 + j] + i * g;
                od[o0 + j] = gate * TanhOp.Apply(next);
                od[o0 + units + j] = next;
            }
        }
        return Tensor.Wrap(o, stackalloc int[] { rows, 2 * units });
    }

    public (Tensor Gates, Tensor C) LstmCellBackward(Tensor gates, Tensor c, Tensor next, Tensor grad)
    {
        ArgumentNullException.ThrowIfNull(gates);
        ArgumentNullException.ThrowIfNull(c);
        ArgumentNullException.ThrowIfNull(next);
        ArgumentNullException.ThrowIfNull(grad);
        int rows = c.SizeOf(0), units = c.SizeOf(1);
        var dGates = Tensor.NewStorage(this, rows * 4 * units);
        var dC = Tensor.NewStorage(this, rows * units);
        float[] gd = A(StorageOf(gates)), cd = A(StorageOf(c)), nd = A(StorageOf(next)), gr = A(StorageOf(grad));
        float[] dg = A(dGates), dc = A(dC);
        for (int r = 0; r < rows; r++)
        {
            int g0 = r * 4 * units, c0 = r * units, o0 = r * 2 * units;
            for (int j = 0; j < units; j++)
            {
                var (i, f, g, gate) = LstmGates(gd, g0, units, j);
                float tc = TanhOp.Apply(nd[o0 + units + j]);
                float gh = gr[o0 + j];
                float gc = gr[o0 + units + j] + gh * gate * (1f - tc * tc);
                dg[g0 + j] = gc * g * i * (1f - i);
                dg[g0 + units + j] = gc * cd[c0 + j] * f * (1f - f);
                dg[g0 + 2 * units + j] = gc * i * (1f - g * g);
                dg[g0 + 3 * units + j] = gh * tc * gate * (1f - gate);
                dc[c0 + j] = gc * f;
            }
        }
        return (Tensor.Wrap(dGates, gates.ShapeArray), Tensor.Wrap(dC, c.ShapeArray));
    }

    static (float I, float F, float G, float O) LstmGates(float[] gates, int row, int units, int j) =>
        (SigmoidOp.Apply(gates[row + j]), SigmoidOp.Apply(gates[row + units + j]),
         TanhOp.Apply(gates[row + 2 * units + j]), SigmoidOp.Apply(gates[row + 3 * units + j]));

    public Tensor GruCell(Tensor gates, Tensor hidden)
    {
        ArgumentNullException.ThrowIfNull(gates);
        ArgumentNullException.ThrowIfNull(hidden);
        int rows = hidden.SizeOf(0), units = hidden.SizeOf(1);
        var o = Tensor.NewStorage(this, rows * units);
        float[] gd = A(StorageOf(gates)), hd = A(StorageOf(hidden)), od = A(o);
        for (int r = 0; r < rows; r++)
        {
            int g0 = r * 6 * units, h0 = r * units;
            for (int j = 0; j < units; j++)
            {
                var (_, z, n) = GruGates(gd, g0, units, j);
                od[h0 + j] = n + z * (hd[h0 + j] - n);
            }
        }
        return Tensor.Wrap(o, hidden.ShapeArray);
    }

    public (Tensor Gates, Tensor Hidden) GruCellBackward(Tensor gates, Tensor hidden, Tensor next, Tensor grad)
    {
        ArgumentNullException.ThrowIfNull(gates);
        ArgumentNullException.ThrowIfNull(hidden);
        ArgumentNullException.ThrowIfNull(grad);
        int rows = hidden.SizeOf(0), units = hidden.SizeOf(1);
        var dGates = Tensor.NewStorage(this, rows * 6 * units);
        var dHidden = Tensor.NewStorage(this, rows * units);
        float[] gd = A(StorageOf(gates)), hd = A(StorageOf(hidden)), gr = A(StorageOf(grad));
        float[] dg = A(dGates), dh = A(dHidden);
        for (int r = 0; r < rows; r++)
        {
            int g0 = r * 6 * units, h0 = r * units;
            for (int j = 0; j < units; j++)
            {
                var (reset, z, n) = GruGates(gd, g0, units, j);
                float g = gr[h0 + j];
                float dn = g * (1f - z) * (1f - n * n);
                float dr = dn * gd[g0 + 5 * units + j] * reset * (1f - reset);
                float dz = g * (hd[h0 + j] - n) * z * (1f - z);
                dg[g0 + j] = dg[g0 + 3 * units + j] = dr;
                dg[g0 + units + j] = dg[g0 + 4 * units + j] = dz;
                dg[g0 + 2 * units + j] = dn;
                dg[g0 + 5 * units + j] = dn * reset;
                dh[h0 + j] = g * z;
            }
        }
        return (Tensor.Wrap(dGates, gates.ShapeArray), Tensor.Wrap(dHidden, hidden.ShapeArray));
    }

    static (float R, float Z, float N) GruGates(float[] gates, int row, int units, int j)
    {
        float reset = SigmoidOp.Apply(gates[row + j] + gates[row + 3 * units + j]);
        float z = SigmoidOp.Apply(gates[row + units + j] + gates[row + 4 * units + j]);
        float n = TanhOp.Apply(gates[row + 2 * units + j] + reset * gates[row + 5 * units + j]);
        return (reset, z, n);
    }
}
