using System;
using GodotRL.Seeding;
using GodotRL.Tensors;

namespace GodotRL.Actions;

/// <summary>
/// Continuous branches, unsquashed: <c>n</c> means then <c>n</c> learned log stds. Training log-probs are of
/// the raw network-unit sample; the agent gets <c>range.FromUnit(clamp(μ + e^{clamp(ls)}·T·ε, -1, 1))</c>.
/// </summary>
public sealed class GaussianHead : ActionHeadKind
{
    static readonly float HalfLog2Pi = 0.5f * MathF.Log(2f * MathF.PI);

    public override string Id => "gaussian";
    public override string Label => "Gaussian";
    public override HeadCaps Caps => HeadCaps.Reparameterized;
    public override int? DefaultRank(ActionBranchKind kind) => kind == ActionBranchKind.Continuous ? 0 : null;
    public override int ParameterSize(ActionBranch branch) => 2 * branch.Size;
    public override HeadParameterSource ParameterSource(ActionBranch branch) => new(branch.Size, branch.Size);

    public override IDistribution Build(Tensor parameters, in BranchSlot slot, in HeadInputs inputs) =>
        new Distribution().Filled(parameters, slot, inputs);

    public override IDistribution Rebuild(IDistribution previous, Tensor parameters, in BranchSlot slot, in HeadInputs inputs) =>
        (previous as Distribution ?? new Distribution()).Filled(parameters, slot, inputs);

    /// <summary>A squashed head's means, and its usual spread.</summary>
    public override bool StartFrom(ActionHeadKind other, in HeadWeights from, ReadOnlySpan<float> typical, in HeadWeights to)
    {
        if (other is not TanhGaussianHead) return false;
        int size = to.Learned.Length;
        for (int k = 0; k < size; k++)
        {
            for (int i = 0; i < to.Inputs; i++) to.From(i, k) = from.From(i, k);
            to.Bias[k] = from.Bias[k];
            to.Learned[k] = ContinuousRange.ClampLogStd(typical[size + k]);
        }
        return true;
    }

    /// <summary>Back to the spread of a new policy: log std 0.</summary>
    public override bool ExploreAgain(in HeadWeights weights)
    {
        for (int k = 0; k < weights.Learned.Length; k++) weights.Learned[k] = MathF.Max(0f, weights.Learned[k]);
        return true;
    }

    public override IHeadKernel Kernel(in BranchSlot slot) => new NormalKernel(slot.Range, slot.ValueSize);

    sealed class Distribution : IDistribution
    {
        ContinuousRange _range;
        int _rows;
        int _size;

        public Distribution Filled(Tensor parameters, in BranchSlot slot, in HeadInputs inputs)
        {
            _range = slot.Range;
            _rows = parameters.SizeOf(0);
            _size = slot.ValueSize;
            Mean = parameters.SliceLast(0, _size);
            var logStd = parameters.SliceLast(_size, _size).Clamp(ContinuousRange.MinLogStd, ContinuousRange.MaxLogStd);
            if (HeadTensors.TemperatureColumn(inputs, _rows) is { } temperature) logStd = logStd + temperature.Log();
            LogStd = logStd;
            return this;
        }

        /// <summary>[rows, n], network units.</summary>
        Tensor Mean { get; set; } = null!;
        /// <summary>[rows, n], clamped, temperature included.</summary>
        Tensor LogStd { get; set; } = null!;

        public Tensor Sample(Rng rng)
        {
            var mean = Mean.Read();
            var logStd = LogStd.Read();
            var values = Tensor.Zeros(_rows, _size);
            using var write = values.OpenWrite();
            for (int i = 0; i < mean.Length; i++) write.Values[i] = mean[i] + MathF.Exp(logStd[i]) * rng.NextGaussian();
            return values;
        }

        public (Tensor Value, Tensor LogProb) RSample(Rng rng)
        {
            var noise = Tensor.Randn(rng, _rows, _size);
            var value = Mean + LogStd.Exp() * noise;
            var logProb = (noise.Square() * -0.5f - LogStd - HalfLog2Pi).Sum(-1);
            return (value, logProb);
        }

        public Tensor Mode() => Mean.Detach().Copy();

        public Tensor LogProb(Tensor values)
        {
            var z = (values - Mean) / LogStd.Exp();
            return (z.Square() * -0.5f - LogStd - HalfLog2Pi).Sum(-1);
        }

        public Tensor Entropy() => (LogStd + (0.5f + HalfLog2Pi)).Sum(-1);

        /// <summary>Means in agent units, then stds in agent units.</summary>
        public void WritePreview(int row, Span<float> into)
        {
            var mean = Mean.Read().Slice(row * _size, _size);
            var logStd = LogStd.Read().Slice(row * _size, _size);
            for (int k = 0; k < _size; k++)
            {
                into[k] = _range.FromUnit(Math.Clamp(mean[k], -1f, 1f));
                into[_size + k] = _range.StdToAgent(MathF.Exp(logStd[k]));
            }
        }
    }

    sealed class NormalKernel(ContinuousRange range, int size) : IHeadKernel
    {
        public void Act(ReadOnlySpan<float> parameters, ReadOnlySpan<byte> mask, in ActMode mode, Rng rng, Span<float> action)
        {
            for (int k = 0; k < size; k++)
            {
                float value = parameters[k];
                if (!mode.Greedy)
                    value += MathF.Exp(ContinuousRange.ClampLogStd(parameters[size + k])) * mode.Temperature * rng.NextGaussian();
                action[k] = range.FromUnit(Math.Clamp(value, -1f, 1f));
            }
        }
    }
}
