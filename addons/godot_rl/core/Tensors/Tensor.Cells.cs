using System;
using GodotRL.Devices;

namespace GodotRL.Tensors;

public sealed partial class Tensor
{
    /// <summary>
    /// One LSTM step from gate pre-activations <c>[rows, 4u]</c> (i, f, g, o) and the cell <c>[rows, u]</c>:
    /// <c>[rows, 2u]</c>, the new output <c>h'</c> then the new cell <c>c'</c> (see <see cref="Ops.LstmCell"/>).
    /// </summary>
    public static Tensor LstmCell(Tensor gates, Tensor cell)
    {
        ArgumentNullException.ThrowIfNull(gates);
        ArgumentNullException.ThrowIfNull(cell);
        int units = CellUnits(gates, cell, 4, "LstmCell");
        var device = SameDevice(gates, cell, "LstmCell");
        if (device is IFusedLstm fused)
        {
            var y = fused.LstmCell(gates, cell);
            return Result(y.Storage, y._shape, Ops.LstmCell, default, gates, cell);
        }
        var i = gates.SliceLast(0, units).Sigmoid();
        var f = gates.SliceLast(units, units).Sigmoid();
        var g = gates.SliceLast(2 * units, units).Tanh();
        var o = gates.SliceLast(3 * units, units).Sigmoid();
        var next = f * cell + i * g;
        return Concat([o * next.Tanh(), next]);
    }

    /// <summary>
    /// One GRU step from gate pre-activations <c>[rows, 6u]</c> (the input's r, z, n, then the state's) and the state
    /// <c>[rows, u]</c>: the new state <c>[rows, u]</c> (see <see cref="Ops.GruCell"/>).
    /// </summary>
    public static Tensor GruCell(Tensor gates, Tensor hidden)
    {
        ArgumentNullException.ThrowIfNull(gates);
        ArgumentNullException.ThrowIfNull(hidden);
        int units = CellUnits(gates, hidden, 6, "GruCell");
        var device = SameDevice(gates, hidden, "GruCell");
        if (device is IFusedGru fused)
        {
            var y = fused.GruCell(gates, hidden);
            return Result(y.Storage, y._shape, Ops.GruCell, default, gates, hidden);
        }
        var r = (gates.SliceLast(0, units) + gates.SliceLast(3 * units, units)).Sigmoid();
        var z = (gates.SliceLast(units, units) + gates.SliceLast(4 * units, units)).Sigmoid();
        var n = (gates.SliceLast(2 * units, units) + r * gates.SliceLast(5 * units, units)).Tanh();
        return n + z * (hidden - n);
    }

    static int CellUnits(Tensor gates, Tensor state, int gateCount, string op)
    {
        if (gates.Rank != 2 || state.Rank != 2 || gates._shape[0] != state._shape[0] || gates._shape[1] != gateCount * state._shape[1])
            throw new ArgumentException($"{op}: gates {ShapeUtil.Format(gates._shape)} must be [rows, {gateCount}·u] for a state " +
                                        $"{ShapeUtil.Format(state._shape)} of [rows, u].");
        return state._shape[1];
    }
}
