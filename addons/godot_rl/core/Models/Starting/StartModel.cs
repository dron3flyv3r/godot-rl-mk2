using System;

namespace GodotRL.Models.Starting;

/// <summary>
/// The trained model a new run begins with (<see cref="Training.TrainerContext.Start"/>). Its policy and observation scaling
/// go into the new trainer; the value estimate starts fresh, because a model file holds none.
/// </summary>
public sealed record StartModel
{
    public StartModel(ModelFile model, string name)
    {
        Model = model ?? throw new ArgumentNullException(nameof(model));
        Name = name ?? throw new ArgumentNullException(nameof(name));
    }

    public ModelFile Model { get; }
    /// <summary>What messages call it: its file name.</summary>
    public string Name { get; }
    /// <summary>The first updates, which train only what the policy does not read (<see cref="Algorithms.HeldWeights"/>); null: as many as the algorithm needs
    /// (<see cref="Algorithms.AlgorithmTraits.WarmUpUpdates"/>).</summary>
    public int? WarmUpUpdates { get; init; }
    /// <summary>Makes the policy less sure of its actions at the start (<see cref="Actions.ActionHeadKind.ExploreAgain"/>).</summary>
    public bool ExploreAgain { get; init; }
}
