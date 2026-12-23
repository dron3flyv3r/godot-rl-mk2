using GodotRL.NN;
using GodotRL.NN.Layers;
using GodotRL.Tensors;

namespace GodotRL.Algorithms.Teams;

/// <summary>
/// Self-attention over a team's members and one summary of them: [rows, members, units] with a mask to [rows, units]. The
/// order of the members does not matter, and neither does how many places are empty.
/// </summary>
public sealed class MemberAttention : Module
{
    readonly LinearLayer _queries, _keys, _values, _joined;
    readonly LayerNormLayer _normalize;
    readonly MaskedAttention _attention;
    readonly int _units;

    public MemberAttention(int units, int heads)
    {
        _units = units;
        _attention = new MaskedAttention(heads);
        _queries = new LinearLayer(units, units, bias: false);
        _keys = new LinearLayer(units, units, bias: false);
        _values = new LinearLayer(units, units, bias: false);
        _joined = new LinearLayer(units, units);
        _normalize = new LayerNormLayer(new LayerNormSettings(), ShapeList.Of(units));
    }

    public Tensor Summarize(Tensor members, Tensor mask)
    {
        int rows = mask.SizeOf(0), count = mask.SizeOf(1);
        var flat = members.Reshape(rows * count, _units);
        var seen = _attention.Of(Members(_queries, flat, rows, count), Members(_keys, flat, rows, count), Members(_values, flat, rows, count), mask);
        var each = _normalize.Forward(flat + _joined.Forward(seen.Reshape(rows * count, _units)));
        var there = mask.Reshape(rows, count, 1);
        var many = (mask.Sum(1, keepDim: true) - 1f).Relu() + 1f;
        return (each.Reshape(rows, count, _units) * there).Sum(1) / many;
    }

    Tensor Members(LinearLayer layer, Tensor flat, int rows, int count) => layer.Forward(flat).Reshape(rows, count, _units);
}
