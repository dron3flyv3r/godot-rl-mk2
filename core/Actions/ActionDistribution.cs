using System;
using GodotRL.Seeding;
using GodotRL.Tensors;

namespace GodotRL.Actions;

/// <summary>The product of the branches' distributions over one parameter row per agent. No switch on kinds.</summary>
public sealed class ActionDistribution : IDistribution
{
    public ActionDistribution(ActionLayout layout, Tensor parameters, in HeadInputs inputs) => throw new NotImplementedException();

    public Tensor Sample(Rng rng) => throw new NotImplementedException();
    public (Tensor Value, Tensor LogProb) RSample(Rng rng) => throw new NotImplementedException();
    public Tensor Mode() => throw new NotImplementedException();
    public Tensor LogProb(Tensor values) => throw new NotImplementedException();
    public Tensor Entropy() => throw new NotImplementedException();
    public void WritePreview(int row, Span<float> into) => throw new NotImplementedException();
}
