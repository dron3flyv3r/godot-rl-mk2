using System;
using GodotRL.Devices;

namespace GodotRL.Tensors;

public static partial class Ops
{
    // Memory cells. Recorded only on an IFusedLstm / IFusedGru device; elsewhere a cell is its composite in tensor ops.
    /// <summary>
    /// Gate pre-activations <c>[rows, 4u]</c> (i, f, g, o) and cell <c>c [rows, u]</c> → <c>[rows, 2u]</c>: <c>h'</c> then
    /// <c>c'</c>, with <c>c' = σ(f)·c + σ(i)·tanh(g)</c> and <c>h' = σ(o)·tanh(c')</c>.
    /// </summary>
    public static readonly OpKind LstmCell = OpKind.Builtin("lstm_cell", "LSTM cell", OpFamily.Function, CellGrad.Lstm);
    /// <summary>
    /// Gate pre-activations <c>[rows, 6u]</c>: the input's (r, z, n) then the state's (r, z, n); and <c>h [rows, u]</c> →
    /// <c>h' = n + z·(h − n)</c> with <c>r = σ(x_r + h_r)</c>, <c>z = σ(x_z + h_z)</c>, <c>n = tanh(x_n + r·h_n)</c>.
    /// </summary>
    public static readonly OpKind GruCell = OpKind.Builtin("gru_cell", "GRU cell", OpFamily.Function, CellGrad.Gru);

    static class CellGrad
    {
        public static void Lstm(in BackwardContext c, Span<Tensor?> g)
        {
            var (gates, cell) = ((IFusedLstm)c.Inputs[0].Device).LstmCellBackward(c.Inputs[0], c.Inputs[1], c.Output, c.Grad);
            g[0] = gates;
            g[1] = cell;
        }

        public static void Gru(in BackwardContext c, Span<Tensor?> g)
        {
            var (gates, hidden) = ((IFusedGru)c.Inputs[0].Device).GruCellBackward(c.Inputs[0], c.Inputs[1], c.Output, c.Grad);
            g[0] = gates;
            g[1] = hidden;
        }
    }
}
