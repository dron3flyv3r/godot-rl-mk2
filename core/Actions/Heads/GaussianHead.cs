using System;
using GodotRL.Tensors;

namespace GodotRL.Actions;

/// <summary>
/// Continuous branches, unsquashed: <c>n</c> means then <c>n</c> learned log stds. Training log-probs are of
/// the raw network-unit sample; the agent gets <c>range.FromUnit(clamp(μ + e^{clamp(ls)}·T·ε, -1, 1))</c>.
/// </summary>
public sealed class GaussianHead : ActionHeadKind
{
    public override string Id => "gaussian";
    public override string Label => "Gaussian";
    public override HeadCaps Caps => HeadCaps.Reparameterized;
    public override int? DefaultRank(ActionBranchKind kind) => kind == ActionBranchKind.Continuous ? 0 : null;
    public override int ParameterSize(ActionBranch branch) => 2 * branch.Size;
    public override HeadParameterSource ParameterSource(ActionBranch branch) => new(branch.Size, branch.Size);

    public override IDistribution Build(Tensor parameters, in BranchSlot slot, in HeadInputs inputs) => throw new NotImplementedException();
    public override IHeadKernel Kernel(in BranchSlot slot) => throw new NotImplementedException();
}
