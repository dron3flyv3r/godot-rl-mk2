using System;
using GodotRL.Actions;
using GodotRL.Seeding;
using GodotRL.Tensors;

namespace GodotRL.Testing;

/// <summary>
/// Conformance kit for heads: sizes, the kernel's greedy action against the distribution's mode, kernel samples
/// against distribution samples, log-probabilities against the entropy, masks, bounds, a discrete head's greedy
/// ties (<see cref="ActionHeadKind.GreedyTie"/>), the reparameterized gradient, and allocations: after warm-up the kernel allocates nothing, and the distribution's sample, mode,
/// log-prob and entropy allocate no more for many rows than for few (storage comes from the
/// <see cref="TensorArena"/>). Throws <see cref="ConformanceFailure"/> naming the check.
/// </summary>
public static class HeadConformance
{
    const int GreedyRows = 16;
    const int Draws = 20_000;
    const float ParameterSpread = 0.75f;
    const float GradientStep = 1e-2f;
    const int FewRows = 4, ManyRows = 64;

    /// <summary>
    /// Runs every check of <paramref name="head"/> on <paramref name="branch"/> with fixed seeds. Exact comparisons
    /// (greedy actions) use <paramref name="tolerance"/>; sampled statistics <see cref="Tolerance.Statistical"/>;
    /// gradients <see cref="Tolerance.Gradient"/>.
    /// </summary>
    public static void Check(ActionHeadKind head, ActionBranch branch, Tolerance tolerance)
    {
        ArgumentNullException.ThrowIfNull(head);
        ArgumentNullException.ThrowIfNull(branch);
        var subject = new Subject(head, new ActionSpec(branch.With(head)).Layout);
        CheckSizes(subject);
        CheckGreedy(subject, tolerance);
        CheckSampling(subject);
        if (head.Caps.HasFlag(HeadCaps.Reparameterized)) CheckReparameterizedGradient(subject);
        CheckAllocations(subject);
        if (head.Caps.HasFlag(HeadCaps.Discrete)) CheckGreedyTies(subject, tolerance);
    }

    /// <summary>One head on a single-branch layout, with the parameter rows and masks every check uses.</summary>
    sealed class Subject
    {
        public Subject(ActionHeadKind head, ActionLayout layout)
        {
            Head = head;
            Layout = layout;
            Slot = layout.Slots[0];
            var rng = new Rng(0xC0FFEE);
            Parameters = new float[GreedyRows * Slot.ParamSize];
            for (int i = 0; i < Parameters.Length; i++) Parameters[i] = (rng.NextFloat() * 2f - 1f) * ParameterSpread;
            Masks = new byte[GreedyRows * Slot.MaskSize];
            for (int r = 0; r < GreedyRows; r++)
                for (int m = 0; m < Slot.MaskSize; m++)
                    Masks[r * Slot.MaskSize + m] = (byte)(Slot.MaskSize > 1 && m == r % Slot.MaskSize ? 0 : 1);
        }

        public ActionHeadKind Head { get; }
        public ActionLayout Layout { get; }
        public BranchSlot Slot { get; }
        public ActionBranch Branch => Layout.Spec.Branches[0];
        public float[] Parameters { get; }
        public byte[] Masks { get; }

        public string Name => $"head '{Head.Id}'";

        public ReadOnlySpan<float> ParameterRow(int row) => Parameters.AsSpan(row * Slot.ParamSize, Slot.ParamSize);
        public ReadOnlySpan<byte> MaskRow(int row) => Masks.AsSpan(row * Slot.MaskSize, Slot.MaskSize);

        /// <summary>The distribution over the parameter and mask rows <paramref name="sources"/> (or over <paramref name="parameters"/> with those masks).</summary>
        public ActionDistribution Distribution(int[] sources, Tensor? parameters = null)
        {
            var (gathered, mask) = Inputs(sources);
            return new ActionDistribution(Layout, parameters ?? gathered, new HeadInputs(mask, null));
        }

        /// <summary>The parameter rows <paramref name="sources"/> as a tensor, and their masks (null when the slot has none).</summary>
        public (Tensor Parameters, Tensor? Mask) Inputs(int[] sources)
        {
            var parameters = Tensor.From(Gather(Parameters, Slot.ParamSize, sources), sources.Length, Slot.ParamSize);
            if (Slot.MaskSize == 0) return (parameters, null);
            var bytes = Gather(Masks, Slot.MaskSize, sources);
            var values = new float[bytes.Length];
            for (int i = 0; i < values.Length; i++) values[i] = bytes[i];
            return (parameters, Tensor.From(values, sources.Length, Slot.MaskSize));
        }

        /// <summary>The scale a value is compared at: a continuous value's half range, else 1.</summary>
        public float ValueScale => Branch.Kind == ActionBranchKind.Continuous ? MathF.Max(MathF.Abs(Slot.Range.Scale), 1e-6f) : 1f;

        static T[] Gather<T>(T[] source, int width, int[] rows)
        {
            var result = new T[rows.Length * width];
            for (int i = 0; i < rows.Length; i++) source.AsSpan(rows[i] * width, width).CopyTo(result.AsSpan(i * width, width));
            return result;
        }
    }

    static void CheckSizes(Subject s)
    {
        var branch = s.Branch;
        Expect(s.Slot.ParamSize == s.Head.ParameterSize(branch), s, "the slot's parameter size differs from ParameterSize");
        var source = s.Head.ParameterSource(branch);
        Expect(source.Computed + source.Learned == s.Slot.ParamSize, s,
            $"ParameterSource ({source.Computed} + {source.Learned}) does not add up to ParameterSize {s.Slot.ParamSize}");
        using var _ = Autograd.NoGrad();
        var distribution = s.Distribution(AllRows());
        ExpectShape(distribution.Mode(), [GreedyRows, s.Slot.ValueSize], s, "Mode");
        ExpectShape(distribution.Sample(new Rng(1)), [GreedyRows, s.Slot.ValueSize], s, "Sample");
        ExpectShape(distribution.Entropy(), [GreedyRows], s, "Entropy");
        ExpectShape(distribution.LogProb(distribution.Mode()), [GreedyRows], s, "LogProb");
    }

    static void CheckGreedy(Subject s, Tolerance tolerance)
    {
        using var _ = Autograd.NoGrad();
        var expected = new float[GreedyRows * s.Slot.ValueSize];
        s.Layout.ToAgent(s.Distribution(AllRows()).Mode().Read(), expected, GreedyRows);
        var action = new float[s.Slot.ValueSize];
        var rng = new Rng(2);
        for (int row = 0; row < GreedyRows; row++)
        {
            s.Slot.Kernel.Act(s.ParameterRow(row), s.MaskRow(row), ActMode.Deterministic, rng, action);
            for (int k = 0; k < action.Length; k++)
            {
                float want = expected[row * s.Slot.ValueSize + k];
                Expect(tolerance.Close(action[k], want), s,
                    $"row {row} value {k}: the kernel's greedy action is {action[k]}, the distribution's mode gives {want}");
            }
        }
    }

    /// <summary>
    /// Nudging one parameter by a fraction of <paramref name="tolerance"/> may flip a greedy value only between values
    /// the head calls a tie, on both the first and the nudged parameters; the greedy value of the spread rows ties with
    /// no other value any row picks. Rows: every spread row and a row of equal parameters (where most heads tie).
    /// </summary>
    static void CheckGreedyTies(Subject s, Tolerance tolerance)
    {
        int width = s.Slot.ParamSize, size = s.Slot.ValueSize;
        var rows = new float[(GreedyRows + 1) * width];
        s.Parameters.CopyTo(rows, 0);
        var greedy = new float[(GreedyRows + 1) * size];
        for (int row = 0; row <= GreedyRows; row++) ActGreedy(s, rows.AsSpan(row * width, width), greedy.AsSpan(row * size, size));

        var nudged = new float[width];
        var flipped = new float[size];
        for (int row = 0; row <= GreedyRows; row++)
        {
            var parameters = rows.AsSpan(row * width, width);
            var picked = greedy.AsSpan(row * size, size);
            for (int i = 0; i < width; i++)
                foreach (float direction in (ReadOnlySpan<float>)[1f, -1f])
                {
                    parameters.CopyTo(nudged);
                    nudged[i] += direction * 0.25f * (tolerance.Absolute + tolerance.Relative * MathF.Abs(nudged[i]));
                    ActGreedy(s, nudged, flipped);
                    for (int k = 0; k < size; k++)
                        if (flipped[k] != picked[k])
                            Expect(s.Head.GreedyTie(parameters, s.Slot, k, flipped[k], picked[k], tolerance)
                                && s.Head.GreedyTie(nudged, s.Slot, k, picked[k], flipped[k], tolerance), s,
                                $"row {row} value {k}: nudging parameter {i} within the tolerance flips the greedy value " +
                                $"{picked[k]} to {flipped[k]}, but GreedyTie does not call them a tie");
                }
        }

        for (int row = 0; row < GreedyRows; row++)
            for (int k = 0; k < size; k++)
                for (int other = 0; other <= GreedyRows; other++)
                {
                    float mine = greedy[row * size + k], theirs = greedy[other * size + k];
                    Expect(mine == theirs || !s.Head.GreedyTie(rows.AsSpan(row * width, width), s.Slot, k, mine, theirs, tolerance), s,
                        $"row {row} value {k}: GreedyTie calls {mine} and {theirs} a tie though the parameters are spread apart");
                }
    }

    static void ActGreedy(Subject s, ReadOnlySpan<float> parameters, Span<float> action) =>
        s.Slot.Kernel.Act(parameters, default, ActMode.Deterministic, new Rng(9), action);

    static void CheckSampling(Subject s)
    {
        using var _ = Autograd.NoGrad();
        const int row = 0;
        int size = s.Slot.ValueSize;
        var distribution = s.Distribution(new int[Draws]);
        var stored = distribution.Sample(new Rng(3));
        var fromDistribution = new float[Draws * size];
        s.Layout.ToAgent(stored.Read(), fromDistribution, Draws);

        var fromKernel = new float[Draws * size];
        var rng = new Rng(4);
        var mode = ActMode.Sample();
        for (int d = 0; d < Draws; d++) s.Slot.Kernel.Act(s.ParameterRow(row), s.MaskRow(row), mode, rng, fromKernel.AsSpan(d * size, size));

        CheckMasked(s, row, fromKernel, "kernel");
        CheckMasked(s, row, fromDistribution, "distribution");
        if (s.Head.Caps.HasFlag(HeadCaps.Bounded))
        {
            CheckBounded(s, fromKernel, "kernel");
            CheckBounded(s, fromDistribution, "distribution");
        }
        CheckMoments(s, fromKernel, fromDistribution);
        CheckEntropy(s, distribution, stored);
    }

    static void CheckMasked(Subject s, int row, float[] values, string source)
    {
        if (s.Slot.MaskSize != s.Branch.Size || s.Slot.ValueSize != 1) return;
        var mask = s.MaskRow(row);
        foreach (float value in values)
        {
            int choice = (int)MathF.Round(value);
            Expect(choice >= 0 && choice < mask.Length && mask[choice] != 0, s, $"the {source} picked the masked or invalid choice {value}");
        }
    }

    static void CheckBounded(Subject s, float[] values, string source)
    {
        float low = MathF.Min(s.Slot.Range.Low, s.Slot.Range.High), high = MathF.Max(s.Slot.Range.Low, s.Slot.Range.High);
        foreach (float value in values)
            Expect(value >= low && value <= high, s, $"a {source} sample {value} lies outside [{low}, {high}]");
    }

    static void CheckMoments(Subject s, float[] fromKernel, float[] fromDistribution)
    {
        var statistical = Tolerance.Statistical;
        int size = s.Slot.ValueSize;
        float scale = s.ValueScale;
        for (int k = 0; k < size; k++)
        {
            var (kernelMean, kernelVariance) = Moments(fromKernel, k, size, scale);
            var (distributionMean, distributionVariance) = Moments(fromDistribution, k, size, scale);
            Expect(statistical.Close(kernelMean, distributionMean), s,
                $"value {k}: kernel samples average {kernelMean}, distribution samples {distributionMean} (in units of {scale})");
            Expect(statistical.Close(kernelVariance, distributionVariance), s,
                $"value {k}: kernel samples vary by {kernelVariance}, distribution samples by {distributionVariance} (in units of {scale}²)");
        }
    }

    static (float Mean, float Variance) Moments(float[] values, int column, int width, float scale)
    {
        double sum = 0, squares = 0;
        int count = values.Length / width;
        for (int i = 0; i < count; i++)
        {
            double v = values[i * width + column] / scale;
            sum += v;
            squares += v * v;
        }
        double mean = sum / count;
        return ((float)mean, (float)(squares / count - mean * mean));
    }

    /// <summary>Log-probs of samples are finite, and their negated mean estimates the entropy.</summary>
    static void CheckEntropy(Subject s, ActionDistribution distribution, Tensor samples)
    {
        var logProbs = distribution.LogProb(samples).Read();
        double sum = 0;
        foreach (float logProb in logProbs)
        {
            Expect(float.IsFinite(logProb), s, $"a sample's log-probability is {logProb}");
            sum += logProb;
        }
        float estimate = (float)(-sum / logProbs.Length);
        float entropy = distribution.Entropy().Read()[0];
        Expect(Tolerance.Statistical.Close(estimate, entropy), s,
            $"the entropy is {entropy}, the Monte Carlo estimate from samples {estimate}");
    }

    /// <summary>d/dparams of Σ w·value + Σ v·logProb of RSample, with fixed noise, against central differences.</summary>
    static void CheckReparameterizedGradient(Subject s)
    {
        const int rows = 2;
        int width = s.Slot.ParamSize;
        var weightsRng = new Rng(5);
        var valueWeights = new float[rows * s.Slot.ValueSize];
        var logProbWeights = new float[rows];
        for (int i = 0; i < valueWeights.Length; i++) valueWeights[i] = weightsRng.NextFloat() * 2f - 1f;
        for (int i = 0; i < logProbWeights.Length; i++) logProbWeights[i] = weightsRng.NextFloat() * 2f - 1f;

        var initial = s.Parameters.AsSpan(0, rows * width).ToArray();
        var parameters = Tensor.From(initial, rows, width);
        parameters.RequiresGrad = true;
        Objective(s, parameters, valueWeights, logProbWeights).Backward();
        var analytic = parameters.Grad?.ToArray() ?? new float[initial.Length];

        var gradient = Tolerance.Gradient;
        using var _ = Autograd.NoGrad();
        for (int i = 0; i < initial.Length; i++)
        {
            var probe = (float[])initial.Clone();
            probe[i] = initial[i] + GradientStep;
            double up = Objective(s, Tensor.From(probe, rows, width), valueWeights, logProbWeights).Item();
            probe[i] = initial[i] - GradientStep;
            double down = Objective(s, Tensor.From(probe, rows, width), valueWeights, logProbWeights).Item();
            float numeric = (float)((up - down) / (2 * GradientStep));
            Expect(gradient.Close(analytic[i], numeric), s,
                $"RSample's gradient for parameter {i} is {analytic[i]}, finite differences give {numeric}");
        }
    }

    static Tensor Objective(Subject s, Tensor parameters, float[] valueWeights, float[] logProbWeights)
    {
        int rows = parameters.SizeOf(0);
        var (value, logProb) = s.Distribution(new int[rows], parameters).RSample(new Rng(6));
        return (value * Tensor.From(valueWeights, rows, s.Slot.ValueSize)).Sum() + (logProb * Tensor.From(logProbWeights, rows)).Sum();
    }

    static void CheckAllocations(Subject s)
    {
        var action = new float[s.Slot.ValueSize];
        var rng = new Rng(7);
        var sample = ActMode.Sample();
        void ActEveryRow()
        {
            for (int row = 0; row < GreedyRows; row++)
            {
                s.Slot.Kernel.Act(s.ParameterRow(row), s.MaskRow(row), ActMode.Deterministic, rng, action);
                s.Slot.Kernel.Act(s.ParameterRow(row), s.MaskRow(row), sample, rng, action);
            }
        }
        long kernel = AllocatedBy(ActEveryRow);
        Expect(kernel == 0, s, $"the kernel allocates {kernel} bytes over {2 * GreedyRows} actions after warm-up; act from the spans it is given");

        long few = DistributionBytes(s, FewRows), many = DistributionBytes(s, ManyRows);
        Expect(few == many, s,
            $"Sample, Mode, LogProb and Entropy allocate {few} bytes for {FewRows} rows and {many} for {ManyRows}; " +
            "make tensors with Tensor operations (the TensorArena supplies their storage), not arrays per call");
    }

    /// <summary>What one decision-and-loss pass over <paramref name="rows"/> rows allocates inside a warmed-up arena.</summary>
    static long DistributionBytes(Subject s, int rows)
    {
        var sources = new int[rows];
        for (int i = 0; i < rows; i++) sources[i] = i % GreedyRows;
        var (parameters, mask) = s.Inputs(sources);
        var inputs = new HeadInputs(mask, null);
        var arena = new TensorArena();
        var rng = new Rng(8);
        void Pass()
        {
            using var scope = arena.Begin();
            using var noGrad = Autograd.NoGrad();
            var distribution = new ActionDistribution(s.Layout, parameters, inputs);
            distribution.LogProb(distribution.Sample(rng));
            distribution.LogProb(distribution.Mode());
            distribution.Entropy();
        }
        return AllocatedBy(Pass);
    }

    static long AllocatedBy(Action run)
    {
        for (int i = 0; i < 3; i++) run();
        long before = GC.GetAllocatedBytesForCurrentThread();
        run();
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    static int[] AllRows()
    {
        var rows = new int[GreedyRows];
        for (int i = 0; i < rows.Length; i++) rows[i] = i;
        return rows;
    }

    static void ExpectShape(Tensor t, int[] shape, Subject s, string what) =>
        Expect(t.Shape.SequenceEqual(shape), s, $"{what} has shape [{string.Join(", ", t.Shape.ToArray())}], expected [{string.Join(", ", shape)}]");

    static void Expect(bool condition, Subject s, string message)
    {
        if (!condition) throw new ConformanceFailure($"{s.Name} on branch '{s.Branch.Name}': {message}.");
    }
}
