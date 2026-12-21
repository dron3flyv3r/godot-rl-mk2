using System.Collections.Generic;
using GodotRL.Algorithms;
using GodotRL.Data;
using GodotRL.Diagnostics;
using GodotRL.NN.Networks;
using GodotRL.Policies;
using GodotRL.Tensors;
using GodotRL.Training;

namespace GodotRL.Config;

/// <summary>
/// The single declaration of an algorithm's settings: a record whose <c>[Hyper]</c> properties are its
/// hyperparameters, and the trainer factory, so a session needs only a config. Everything a generic trainer
/// reads lives here: the policy source, the transforms, the extra loss terms and observation normalization.
/// The run's length is not a config value: it reaches schedules through <see cref="TrainingClock"/>. How
/// often an update runs is the store's rule (<see cref="ExperienceStore.Ready"/>), set up by the algorithm
/// from its own config.
/// </summary>
public abstract record AlgorithmConfig : ITrainerFactory
{
    public static readonly DiagnosticCode NullEntry = ConfigCodes.NullEntry;

    [Hyper(Help = "Scale observations by their running mean and standard deviation (stored in the model).")]
    public bool NormalizeObservations { get; init; } = true;

    [Hyper(Min = 0, SoftMax = 100, Help = "Normalized observations are clipped to ± this.")]
    public float ObservationClip { get; init; } = 10f;

    /// <summary>Code that builds the network; null = the behavior's network, else <see cref="DefaultNetwork"/>.</summary>
    [CodeOnly] public PolicySource? Policy { get; init; }

    /// <summary>Step transforms in order; the trainer puts the <see cref="ObservationNormalizer"/> first when normalizing.</summary>
    [CodeOnly] public List<StepTransform> Transforms { get; init; } = [];

    /// <summary>Extra loss terms, added to their groups after the algorithm's own blocks.</summary>
    [CodeOnly] public List<LossTerm> LossTerms { get; init; } = [];

    /// <summary>
    /// The network when neither the behavior nor <see cref="Policy"/> names one: two layers of 64 with tanh, the actor
    /// and the critic on bodies of their own. A <see cref="NN.Networks.Network"/> converts implicitly; an algorithm
    /// with its own default (twin critics) returns any <see cref="PolicySource"/>.
    /// </summary>
    [CodeOnly] public virtual PolicySource DefaultNetwork => new MlpNetwork([64, 64], Ops.Tanh);

    /// <summary>The declared checks, then <see cref="CheckRules"/>. Not virtual: a subclass cannot skip the base.</summary>
    public void Check(DiagnosticList diagnostics)
    {
        ConfigSchema.Of(GetType()).Check(this, diagnostics);
        for (int i = 0; i < Transforms.Count; i++)
            if (Transforms[i] is null) diagnostics.Error(NullEntry, $"{nameof(Transforms)}.{i}", "is empty: add a transform or remove the entry.");
        for (int i = 0; i < LossTerms.Count; i++)
            if (LossTerms[i] is null) diagnostics.Error(NullEntry, $"{nameof(LossTerms)}.{i}", "is empty: add a loss term or remove the entry.");
        CheckRules(diagnostics);
    }

    protected virtual void CheckRules(DiagnosticList diagnostics) { }

    public abstract ITrainer Create(TrainerContext context);
}
