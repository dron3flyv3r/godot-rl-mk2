using System;
using GodotRL.Seeding;
using GodotRL.Tensors;

namespace GodotRL.Actions;

/// <summary>
/// Continuous branches squashed by tanh (SAC): <c>n</c> means then <c>n</c> log stds, both computed by the network.
/// A sample is <c>a = tanh(u)</c>, <c>u ~ N(μ, e^{2·clamp(ls)})</c>; the stored value is <c>a</c> in (-1, 1), so the
/// agent gets <c>range.FromUnit(a)</c> and every action lies in its range. The log-probability carries the change of
/// variables: <c>log N(u) − Σ log(1 − a² + 1e-6)</c>, with <c>u = atanh(a)</c> for a stored value (clamped to
/// ±(1 − 1e-6) first). The mode is <c>tanh(μ)</c>. Never a default for PPO: it ranks after <see cref="GaussianHead"/>,
/// so an algorithm gets it by requiring <see cref="HeadCaps.Bounded"/>.
/// </summary>
public sealed class TanhGaussianHead : ActionHeadKind
{
    /// <summary>Keeps <c>log(1 − a²)</c> finite where tanh saturates.</summary>
    public const float SquashEpsilon = 1e-6f;

    static readonly float HalfLog2Pi = 0.5f * MathF.Log(2f * MathF.PI);

    public override string Id => "tanh_gaussian";
    public override string Label => "Tanh Gaussian";
    public override HeadCaps Caps => HeadCaps.Reparameterized | HeadCaps.Bounded;
    public override int? DefaultRank(ActionBranchKind kind) => kind == ActionBranchKind.Continuous ? 1 : null;
    public override int ParameterSize(ActionBranch branch) => 2 * branch.Size;
    public override HeadParameterSource ParameterSource(ActionBranch branch) => new(2 * branch.Size, 0);

    public override IDistribution Build(Tensor parameters, in BranchSlot slot, in HeadInputs inputs) =>
        new Distribution().Filled(parameters, slot, inputs);

    public override IDistribution Rebuild(IDistribution previous, Tensor parameters, in BranchSlot slot, in HeadInputs inputs) =>
        (previous as Distribution ?? new Distribution()).Filled(parameters, slot, inputs);

    /// <summary>A Gaussian's means, squashed now, and its learned spread, the same for every observation.</summary>
    public override bool StartFrom(ActionHeadKind other, in HeadWeights from, ReadOnlySpan<float> typical, in HeadWeights to)
    {
        if (other is not GaussianHead) return false;
        int size = from.Learned.Length;
        to.Weight.Clear();
        for (int k = 0; k < size; k++)
        {
            for (int i = 0; i < to.Inputs; i++) to.From(i, k) = from.From(i, k);
            to.Bias[k] = from.Bias[k];
            to.Bias[size + k] = ContinuousRange.ClampLogStd(from.Learned[k]);
        }
        return true;
    }

    public override Tensor Readout(Tensor parameters, in BranchSlot slot)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        return parameters.SliceLast(0, slot.ValueSize).Tanh().Affine(slot.Range.Scale, slot.Range.Shift);
    }

    public override IHeadKernel Kernel(in BranchSlot slot) => new SquashedKernel(slot.Range, slot.ValueSize);

    /// <summary><c>log(1 − a² + ε)</c> per value: the log-derivative of tanh at the pre-squash value.</summary>
    static Tensor LogSquashSlope(Tensor squashed) => (1f - squashed.Square() + SquashEpsilon).Log();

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

        /// <summary>[rows, n], before the squash.</summary>
        Tensor Mean { get; set; } = null!;
        /// <summary>[rows, n], clamped, temperature included.</summary>
        Tensor LogStd { get; set; } = null!;

        public Tensor Sample(Rng rng)
        {
            var mean = Mean.Read();
            var logStd = LogStd.Read();
            var values = Tensor.Zeros(_rows, _size);
            using var write = values.OpenWrite();
            for (int i = 0; i < mean.Length; i++) write.Values[i] = MathF.Tanh(mean[i] + MathF.Exp(logStd[i]) * rng.NextGaussian());
            return values;
        }

        public (Tensor Value, Tensor LogProb) RSample(Rng rng)
        {
            var noise = Tensor.Randn(rng, _rows, _size);
            var value = (Mean + LogStd.Exp() * noise).Tanh();
            var logProb = (noise.Square() * -0.5f - LogStd - HalfLog2Pi - LogSquashSlope(value)).Sum(-1);
            return (value, logProb);
        }

        public Tensor Mode() => Mean.Detach().Tanh();

        public Tensor LogProb(Tensor values)
        {
            var squashed = values.Clamp(-1f + SquashEpsilon, 1f - SquashEpsilon);
            var unsquashed = ((1f + squashed) / (1f - squashed)).Log() * 0.5f;
            var z = (unsquashed - Mean) / LogStd.Exp();
            return (z.Square() * -0.5f - LogStd - HalfLog2Pi - LogSquashSlope(squashed)).Sum(-1);
        }

        /// <summary>
        /// The Gaussian's entropy plus <c>E[Σ log(1 − tanh(u)² + ε)]</c>, the expectation taken by quadrature over the
        /// standard normal (<see cref="SquashQuadrature"/>), so it matches <c>−E[log p(a)]</c> and carries gradients.
        /// </summary>
        public Tensor Entropy()
        {
            var std = LogStd.Exp();
            var entropy = LogStd + (0.5f + HalfLog2Pi);
            var nodes = SquashQuadrature.Nodes;
            var weights = SquashQuadrature.Weights;
            for (int k = 0; k < nodes.Length; k++)
                entropy = entropy + LogSquashSlope((Mean + std * nodes[k]).Tanh()) * weights[k];
            return entropy.Sum(-1);
        }

        /// <summary>Squashed means in agent units, then the pre-squash stds in agent units.</summary>
        public void WritePreview(int row, Span<float> into)
        {
            var mean = Mean.Read().Slice(row * _size, _size);
            var logStd = LogStd.Read().Slice(row * _size, _size);
            for (int k = 0; k < _size; k++)
            {
                into[k] = _range.FromSquashed(mean[k]);
                into[_size + k] = _range.StdToAgent(MathF.Exp(logStd[k]));
            }
        }
    }

    sealed class SquashedKernel(ContinuousRange range, int size) : IHeadKernel
    {
        public void Act(ReadOnlySpan<float> parameters, ReadOnlySpan<byte> mask, in ActMode mode, Rng rng, Span<float> action)
        {
            for (int k = 0; k < size; k++)
            {
                float value = parameters[k];
                if (!mode.Greedy)
                    value += MathF.Exp(ContinuousRange.ClampLogStd(parameters[size + k])) * mode.Temperature * rng.NextGaussian();
                action[k] = range.FromSquashed(value);
            }
        }
    }

    /// <summary>
    /// A trapezoid rule over the standard normal on [−6, 6] in steps of 1/4, weights normalized to 1: within 1e-3 of
    /// the exact expectation of <c>log(1 − tanh(μ + σz)² + ε)</c> for every clamped log std.
    /// </summary>
    static class SquashQuadrature
    {
        const int Count = 49;
        const float Reach = 6f;

        public static readonly float[] Nodes = new float[Count];
        public static readonly float[] Weights = new float[Count];

        static SquashQuadrature()
        {
            double total = 0;
            var density = new double[Count];
            for (int k = 0; k < Count; k++)
            {
                double z = -Reach + 2.0 * Reach * k / (Count - 1);
                Nodes[k] = (float)z;
                density[k] = Math.Exp(-0.5 * z * z);
                total += density[k];
            }
            for (int k = 0; k < Count; k++) Weights[k] = (float)(density[k] / total);
        }
    }
}
