using System;
using GodotRL.Diagnostics;
using GodotRL.Discovery;
using GodotRL.Seeding;
using GodotRL.Tensors;
using GodotRL.Testing;

namespace GodotRL.Actions;

/// <summary>Capabilities an algorithm can require of a head.</summary>
[Flags]
public enum HeadCaps { None = 0, Discrete = 1, Reparameterized = 2, Bounded = 4 }

/// <summary>How the editor draws a head's preview row. Mirrored as <c>RLHeadKernel.HeadPreview</c>.</summary>
public enum HeadPreview : byte { Probabilities = 0, MeanAndStd = 1 }

/// <summary>
/// How a network produces a head's parameter slice: the first <see cref="Computed"/> values from the
/// torso, then <see cref="Learned"/> state-independent trained values (a Gaussian's log std).
/// </summary>
public readonly record struct HeadParameterSource(int Computed, int Learned);

/// <summary>How an action is picked at inference: greedy or sampled, with a temperature.</summary>
public readonly record struct ActMode(bool Greedy, float Temperature)
{
    public static ActMode Deterministic => new(true, 1f);
    public static ActMode Sample(float temperature = 1f) => new(false, temperature);
}

/// <summary>
/// What <see cref="ActionHeadKind.Build"/> gets besides the parameters: the batch's masks [rows, mask size]
/// (null = all allowed) and per-row temperatures [rows] (null = 1).
/// </summary>
public readonly record struct HeadInputs(Tensor? Mask, Tensor? Temperature);

/// <summary>
/// Batched training distribution of one branch (or the product of all, <see cref="ActionDistribution"/>). It runs
/// every decision and minibatch, so it keeps its storage in tensors (<see cref="Tensor.Zeros(ReadOnlySpan{int})"/>
/// then <see cref="Tensor.OpenWrite"/>, <see cref="Tensor.Gather(Tensor)"/>), which an arena scope reuses, not in new arrays.
/// </summary>
public interface IDistribution
{
    /// <summary>[rows, values] in network units, no gradient.</summary>
    Tensor Sample(Rng rng);
    /// <summary>Only for heads with <see cref="HeadCaps.Reparameterized"/>.</summary>
    (Tensor Value, Tensor LogProb) RSample(Rng rng);
    Tensor Mode();
    /// <summary>[rows], of stored (network-unit) values.</summary>
    Tensor LogProb(Tensor values);
    Tensor Entropy();
    void WritePreview(int row, Span<float> into);
}

/// <summary>Allocation-free inference act for one branch. One per branch, built once with the layout.</summary>
public interface IHeadKernel
{
    /// <summary>Reads the branch's parameters and mask slices, writes its action values in agent units.</summary>
    void Act(ReadOnlySpan<float> parameters, ReadOnlySpan<byte> mask, in ActMode mode, Rng rng, Span<float> action);
}

/// <summary>
/// Descriptor of a branch distribution: parameter size, training distribution, inference kernel, stable id
/// in the model header. The GDScript <c>RLHeadKernel</c> with the same id runs it on web and non-.NET builds.
/// </summary>
[GdCatalog("HEADS", KernelBases = ["RLHeadKernel"], KernelScripts = "HEAD_KERNEL_SCRIPTS")]
public abstract class ActionHeadKind : Descriptor
{
    public abstract HeadCaps Caps { get; }
    public abstract int ParameterSize(ActionBranch branch);
    public virtual HeadParameterSource ParameterSource(ActionBranch branch) => new(ParameterSize(branch), 0);
    public virtual int ValueSize(ActionBranch branch) => branch.Kind == ActionBranchKind.Discrete ? 1 : branch.Size;
    public virtual int MaskSize(ActionBranch branch) => branch.Kind == ActionBranchKind.Discrete ? branch.Size : 0;
    public virtual int PreviewSize(ActionBranch branch) => branch.Kind == ActionBranchKind.Discrete ? branch.Size : 2 * branch.Size;

    /// <summary>Rank among default heads for a branch kind; null = never a default.</summary>
    public virtual int? DefaultRank(ActionBranchKind kind) => null;

    public abstract IDistribution Build(Tensor parameters, in BranchSlot slot, in HeadInputs inputs);

    /// <summary>
    /// <see cref="Build"/> that may refill <paramref name="previous"/> (what this kind built for the same slot before,
    /// no longer in use) instead of making a new one: the acting tick rebuilds every decision and allocates nothing
    /// when every head does this. Default: <see cref="Build"/>.
    /// </summary>
    public virtual IDistribution Rebuild(IDistribution previous, Tensor parameters, in BranchSlot slot, in HeadInputs inputs) =>
        Build(parameters, slot, inputs);
    public abstract IHeadKernel Kernel(in BranchSlot slot);

    /// <summary>Stored values to agent units; default copies discrete and maps continuous with <c>FromUnit(clamp(-1, 1))</c>.</summary>
    public virtual void ToAgent(in BranchSlot slot, ReadOnlySpan<float> stored, Span<float> agent)
    {
        if ((Caps & HeadCaps.Discrete) != 0)
        {
            stored.CopyTo(agent);
            return;
        }
        for (int i = 0; i < stored.Length; i++) agent[i] = slot.Range.FromUnit(Math.Clamp(stored[i], -1f, 1f));
    }

    /// <summary>
    /// Whether the greedy values <paramref name="a"/> and <paramref name="b"/> of action value <paramref name="value"/>
    /// both are right for <paramref name="parameters"/> (this branch's slice): their scores agree within
    /// <paramref name="tolerance"/>, so rounding may pick either. Export verify accepts either then. Default: never.
    /// </summary>
    public virtual bool GreedyTie(ReadOnlySpan<float> parameters, in BranchSlot slot, int value, float a, float b, Tolerance tolerance) => false;

    /// <summary>
    /// Takes over an action another kind of head was trained for: writes <paramref name="to"/>, which reads the same inputs, so
    /// that this head acts about as <paramref name="other"/> did with <paramref name="from"/>. <paramref name="typical"/> holds the
    /// other head's parameters, averaged over ordinary observations, for what this head cannot compute from one. False (the default) when it
    /// cannot; the action then starts untrained.
    /// </summary>
    public virtual bool StartFrom(ActionHeadKind other, in HeadWeights from, ReadOnlySpan<float> typical, in HeadWeights to) => false;

    /// <summary>
    /// Makes a trained action try new things again: more spread, the same preferences. False (the default) when the head
    /// leaves that to the algorithm.
    /// </summary>
    public virtual bool ExploreAgain(in HeadWeights weights) => false;

    /// <summary>
    /// What the head says as numbers that can be compared and explained, [rows, values], with gradients: the score of each choice, or each value
    /// of the action in agent units before it is cut to its range. <paramref name="parameters"/> is this branch's slice. The default follows
    /// <see cref="Preview"/>: the log probability of each choice, or the first parameters as means.
    /// </summary>
    public virtual Tensor Readout(Tensor parameters, in BranchSlot slot)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        if (Preview != HeadPreview.Probabilities) return parameters.SliceLast(0, slot.ValueSize).Affine(slot.Range.Scale, slot.Range.Shift);
        if (slot.ValueSize != 1) return parameters;
        int rows = parameters.SizeOf(0);
        var distribution = Build(parameters, slot, default);
        var scores = new Tensor[slot.PreviewSize];
        for (int choice = 0; choice < scores.Length; choice++)
            scores[choice] = distribution.LogProb(Tensor.Full(choice, rows, 1)).Reshape(rows, 1);
        return Tensor.Concat(scores);
    }

    public virtual HeadPreview Preview => Caps.HasFlag(HeadCaps.Discrete) ? HeadPreview.Probabilities : HeadPreview.MeanAndStd;
    public virtual void Check(ActionBranch branch, DiagnosticList diagnostics) { }
}

/// <summary><c>[ActionHead&lt;THead&gt;]</c> on an action field: the branch uses that head. Read by the C# agent runtime.</summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class ActionHeadAttribute<THead> : Attribute where THead : ActionHeadKind;
