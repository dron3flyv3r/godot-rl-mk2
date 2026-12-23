using System.Collections.Generic;
using GodotRL.Actions;
using GodotRL.Data;
using GodotRL.Devices;
using GodotRL.Distributed;
using GodotRL.Models;
using GodotRL.Models.Starting;
using GodotRL.Policies;
using GodotRL.Observations;
using GodotRL.Seeding;
using GodotRL.Teams;

namespace GodotRL.Training;

/// <summary>What a trainer is built for.</summary>
/// <param name="Observation">What the policy sees.</param>
/// <param name="Actions">What the policy picks.</param>
/// <param name="Seeds">Where the trainer's random numbers come from.</param>
public sealed record TrainerContext(ObservationSpec Observation, ActionSpec Actions, SeedSequence Seeds)
{
    /// <summary>The behavior's name.</summary>
    public string Behavior { get; init; } = "";
    /// <summary>What this process is: the only one, a learner or a worker.</summary>
    public ProcessRole Role { get; init; } = ProcessRole.Local;
    /// <summary>The device that does the math.</summary>
    public Device Device { get; init; } = Device.Current;
    /// <summary>Changes made to the steps before they are learned from.</summary>
    public IReadOnlyList<StepTransform> Transforms { get; init; } = [];
    /// <summary>
    /// Your own network; null: the config's.
    /// <para>The behavior's network script, traced when the policy is built.</para>
    /// </summary>
    public PolicySource? Network { get; init; }
    /// <summary>
    /// The run's length in steps; null: no budget.
    /// <para>The source of <see cref="Config.TrainingClock"/>.</para>
    /// </summary>
    public long? TotalSteps { get; init; }
    /// <summary>The trained model the run begins with; null: from nothing. Leave it out for a run that resumes.</summary>
    public StartModel? Start { get; init; }
    /// <summary>The teams the behavior's agents play in, when the scene records them; null: each agent plays for itself.</summary>
    public TeamSpec? Team { get; init; }
    /// <summary>The pace of the sessions this one ends with.</summary>
    internal SchedulePace Pace { get; init; } = new();
    /// <summary>
    /// How the game runs (decision period), written into each model.
    /// <para>What the environment runs at (decision period); written into every model the trainer exports. Null: unknown.</para>
    /// </summary>
    public TrainingConditions? Conditions { get; init; }
}
