using System;
using Godot;
using GodotRL.Bridge;

namespace GodotRL.Academy;

/// <summary>
/// The Academy's settings for one run, read from the GDScript Academy by <see cref="AcademyContract"/> names.
/// <paramref name="CheckpointEvery"/>: the real time between checkpoints; null: only when the run ends.
/// <paramref name="LongTermEvery"/>: the training time between checkpoints that are never deleted; null: none.
/// <paramref name="Seed"/> is as asked (<see cref="AcademyContract.RandomSeed"/> included) until the run is configured.
/// </summary>
internal sealed record AcademySettings(long TotalSteps, float TimeScale, long Seed, string RunsFolder, int ProgressEpisodes, bool PrintProgress, Resource? DefaultAlgorithm = null,
    TimeSpan? CheckpointEvery = null, int KeepCheckpoints = 5, TimeSpan? LongTermEvery = null)
{
    public static readonly AcademySettings Default = new(1_000_000, 1f, AcademyContract.RandomSeed, "user://runs", 100, true);

    /// <summary>The settings of <paramref name="academy"/>; <see cref="Default"/>'s for a property it lacks.</summary>
    public static AcademySettings Read(Node academy)
    {
        Variant Get(StringName name) => academy.Get(name);
        bool Has(StringName name) => Get(name).VariantType != Variant.Type.Nil;
        return new AcademySettings(
            Has(AcademyContract.TotalSteps) ? Get(AcademyContract.TotalSteps).AsInt64() : Default.TotalSteps,
            Has(AcademyContract.TimeScale) ? Get(AcademyContract.TimeScale).AsSingle() : Default.TimeScale,
            Has(AcademyContract.Seed) ? Get(AcademyContract.Seed).AsInt64() : Default.Seed,
            Has(AcademyContract.RunsFolder) ? Get(AcademyContract.RunsFolder).AsString() : Default.RunsFolder,
            Has(AcademyContract.ProgressEpisodes) ? Get(AcademyContract.ProgressEpisodes).AsInt32() : Default.ProgressEpisodes,
            Has(AcademyContract.PrintProgress) ? Get(AcademyContract.PrintProgress).AsBool() : Default.PrintProgress,
            Get(AcademyContract.DefaultAlgorithm).AsGodotObject() as Resource,
            Has(AcademyContract.CheckpointEvery) ? Interval(Get(AcademyContract.CheckpointEvery).AsDouble()) : Default.CheckpointEvery,
            Has(AcademyContract.KeepCheckpoints) ? Get(AcademyContract.KeepCheckpoints).AsInt32() : Default.KeepCheckpoints,
            Has(AcademyContract.LongTermEvery) ? Interval(Get(AcademyContract.LongTermEvery).AsDouble()) : Default.LongTermEvery);
    }

    static TimeSpan? Interval(double minutes) => minutes > 0 ? TimeSpan.FromMinutes(minutes) : null;
}
