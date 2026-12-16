using System;
using GodotRL.Seeding;
using GodotRL.Tensors;

namespace GodotRL.Actions;

/// <summary>
/// Discrete branches: <c>n</c> logits. Training: log-softmax with masked classes at a finite -1e8. Inference:
/// masked argmax (ties: first) or masked softmax(logits / T) sample.
/// </summary>
public sealed class CategoricalHead : ActionHeadKind
{
    /// <summary>Added to a masked class's logit: large but finite, so gradients stay free of NaN.</summary>
    public const float MaskedLogit = -1e8f;

    public override string Id => "categorical";
    public override string Label => "Categorical";
    public override HeadCaps Caps => HeadCaps.Discrete;
    public override int? DefaultRank(ActionBranchKind kind) => kind == ActionBranchKind.Discrete ? 0 : null;
    public override int ParameterSize(ActionBranch branch) => branch.Size;

    public override IDistribution Build(Tensor parameters, in BranchSlot slot, in HeadInputs inputs) =>
        new Distribution().Filled(parameters, slot, inputs);

    public override IDistribution Rebuild(IDistribution previous, Tensor parameters, in BranchSlot slot, in HeadInputs inputs) =>
        (previous as Distribution ?? new Distribution()).Filled(parameters, slot, inputs);

    public override IHeadKernel Kernel(in BranchSlot slot) => new ChoiceKernel();

    sealed class Distribution : IDistribution
    {
        int _rows;
        int _classes;

        public Distribution Filled(Tensor logits, in BranchSlot slot, in HeadInputs inputs)
        {
            _rows = logits.SizeOf(0);
            _classes = slot.ParamSize;
            if (HeadTensors.TemperatureColumn(inputs, _rows) is { } temperature) logits = logits / temperature;
            if (inputs.Mask is { } mask) logits = logits + MaskOffsets(mask, slot);
            LogProbs = logits.LogSoftmax();
            return this;
        }

        /// <summary>[rows, classes], normalized.</summary>
        Tensor LogProbs { get; set; } = null!;

        /// <summary>0 where allowed, <see cref="MaskedLogit"/> where masked.</summary>
        static Tensor MaskOffsets(Tensor mask, in BranchSlot slot) =>
            mask.Detach().SliceLast(slot.Mask, slot.MaskSize).Affine(-MaskedLogit, MaskedLogit);

        public Tensor Sample(Rng rng)
        {
            var logProbs = LogProbs.Read();
            var choices = Tensor.Zeros(_rows, 1);
            using var write = choices.OpenWrite();
            for (int r = 0; r < _rows; r++) write.Values[r] = Draw(logProbs.Slice(r * _classes, _classes), rng.NextFloat());
            return choices;
        }

        /// <summary>Inverse CDF; round-off that leaves <paramref name="u"/> above the total picks the last possible class.</summary>
        static int Draw(ReadOnlySpan<float> logProbs, float u)
        {
            float cumulative = 0f;
            int lastPossible = 0;
            for (int c = 0; c < logProbs.Length; c++)
            {
                float p = MathF.Exp(logProbs[c]);
                if (p <= 0f) continue;
                lastPossible = c;
                cumulative += p;
                if (u < cumulative) return c;
            }
            return lastPossible;
        }

        public (Tensor Value, Tensor LogProb) RSample(Rng rng) =>
            throw new NotSupportedException("A categorical head cannot be reparameterized.");

        public Tensor Mode()
        {
            var logProbs = LogProbs.Read();
            var choices = Tensor.Zeros(_rows, 1);
            using var write = choices.OpenWrite();
            for (int r = 0; r < _rows; r++) write.Values[r] = ArgMax(logProbs.Slice(r * _classes, _classes));
            return choices;
        }

        static int ArgMax(ReadOnlySpan<float> values)
        {
            int best = 0;
            for (int c = 1; c < values.Length; c++)
                if (values[c] > values[best]) best = c;
            return best;
        }

        public Tensor LogProb(Tensor values) => LogProbs.Gather(values);

        public Tensor Entropy() => -(LogProbs.Exp() * LogProbs).Sum(-1);

        public void WritePreview(int row, Span<float> into)
        {
            var logProbs = LogProbs.Read().Slice(row * _classes, _classes);
            for (int c = 0; c < _classes; c++) into[c] = MathF.Exp(logProbs[c]);
        }
    }

    /// <summary>Works in double over the branch's logits, two passes, no scratch.</summary>
    sealed class ChoiceKernel : IHeadKernel
    {
        public void Act(ReadOnlySpan<float> parameters, ReadOnlySpan<byte> mask, in ActMode mode, Rng rng, Span<float> action)
        {
            int best = BestAllowed(parameters, mask);
            if (best < 0)
            {
                action[0] = 0f;
                return;
            }
            action[0] = mode.Greedy ? best : Sampled(parameters, mask, best, mode.Temperature, rng);
        }

        static bool Allowed(ReadOnlySpan<byte> mask, int choice) => mask.IsEmpty || mask[choice] != 0;

        static int BestAllowed(ReadOnlySpan<float> logits, ReadOnlySpan<byte> mask)
        {
            int best = -1;
            for (int c = 0; c < logits.Length; c++)
                if (Allowed(mask, c) && (best < 0 || logits[c] > logits[best])) best = c;
            return best;
        }

        static int Sampled(ReadOnlySpan<float> logits, ReadOnlySpan<byte> mask, int best, float temperature, Rng rng)
        {
            double maxLogit = logits[best], total = 0;
            for (int c = 0; c < logits.Length; c++)
                if (Allowed(mask, c)) total += Math.Exp((logits[c] - maxLogit) / temperature);
            double u = rng.NextDouble() * total;
            int last = best;
            for (int c = 0; c < logits.Length; c++)
            {
                if (!Allowed(mask, c)) continue;
                last = c;
                u -= Math.Exp((logits[c] - maxLogit) / temperature);
                if (u < 0) return c;
            }
            return last;
        }
    }
}
