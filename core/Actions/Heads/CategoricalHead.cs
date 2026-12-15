using System;
using GodotRL.Tensors;

namespace GodotRL.Actions;

/// <summary>
/// Discrete branches: <c>n</c> logits. Training: log-softmax with masked classes at a finite -1e8. Inference:
/// masked argmax (ties: first) or masked softmax(logits / T) sample.
/// </summary>
public sealed class CategoricalHead : ActionHeadKind
{
    public override string Id => "categorical";
    public override string Label => "Categorical";
    public override HeadCaps Caps => HeadCaps.Discrete;
    public override int? DefaultRank(ActionBranchKind kind) => kind == ActionBranchKind.Discrete ? 0 : null;
    public override int ParameterSize(ActionBranch branch) => branch.Size;

    public override IDistribution Build(Tensor parameters, in BranchSlot slot, in HeadInputs inputs) => throw new NotImplementedException();
    public override IHeadKernel Kernel(in BranchSlot slot) => throw new NotImplementedException();
}
