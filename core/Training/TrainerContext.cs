using System.Collections.Generic;
using GodotRL.Actions;
using GodotRL.Data;
using GodotRL.Devices;
using GodotRL.Distributed;
using GodotRL.Models;
using GodotRL.NN.Graphs;
using GodotRL.Observations;
using GodotRL.Seeding;

namespace GodotRL.Training;

/// <summary>What a trainer is built against.</summary>
public sealed record TrainerContext(ObservationSpec Observation, ActionSpec Actions, SeedSequence Seeds)
{
    public string Behavior { get; init; } = "";
    public ProcessRole Role { get; init; } = ProcessRole.Local;
    public Device Device { get; init; } = Device.Current;
    public IReadOnlyList<StepTransform> Transforms { get; init; } = [];
    /// <summary>The behavior's compiled network; null = the config's default template.</summary>
    public NetworkGraph? Network { get; init; }
    /// <summary>Run length (null = no budget); the source of <see cref="Config.TrainingClock"/>.</summary>
    public long? TotalSteps { get; init; }
    /// <summary>What the environment runs at (decision period); written into every model the trainer exports. Null: unknown.</summary>
    public TrainingConditions? Conditions { get; init; }
}
