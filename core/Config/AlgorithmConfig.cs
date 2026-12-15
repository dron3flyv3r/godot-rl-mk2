using System;
using GodotRL.NN.Graphs;
using GodotRL.Training;

namespace GodotRL.Config;

/// <summary>Adam settings shared by configs.</summary>
public sealed record OptimizerSettings
{
    [Hyper(Min = 1e-8, Max = 1, Log = true, Help = "Step size.")] public Schedule LearningRate { get; init; } = 3e-4;
    [Hyper(Min = 0, Help = "Clip the global gradient norm; 0 = off.")] public float MaxGradNorm { get; init; } = 0.5f;
    [Hyper(Min = 0, Log = true, Help = "Adam epsilon.")] public float Epsilon { get; init; } = 1e-5f;
}

/// <summary>
/// The single declaration of an algorithm's settings: a record whose <c>[Hyper]</c> properties are its
/// hyperparameters. It is also the trainer factory, so a session needs only a config.
/// </summary>
public abstract record AlgorithmConfig : ITrainerFactory
{
    [Hyper(Min = 1, Help = "Environment steps to train for.")] public long TotalSteps { get; init; } = 1_000_000;
    [Hyper(Help = "Seed of the run's root sequence.")] public ulong Seed { get; init; }

    /// <summary>The network used when the behavior names none.</summary>
    [CodeOnly] public virtual NetworkTemplate DefaultNetwork => NetworkTemplate.Mlp(64, 64);

    public abstract ITrainer Create(TrainerContext context);
}
