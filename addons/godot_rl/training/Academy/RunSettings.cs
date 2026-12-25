using System;
using Godot;
using GodotRL.Seeding;

namespace GodotRL.Academy;

/// <summary>
/// What every session of a run shares. <paramref name="RunFolder"/> (null: nothing written) holds one folder per
/// behavior and <paramref name="State"/>, written at every checkpoint; <paramref name="Resumes"/>: each behavior's
/// folder resumes from its newest checkpoint. <paramref name="ProgressEpisodes"/>: how many recent episodes the
/// progress reward averages. <paramref name="Preflight"/>: every session runs as a
/// preflight (a throwaway check, nothing written). <paramref name="Seed"/>, <paramref name="RunName"/> and
/// <paramref name="Scene"/> describe the run in each session's run.json; a run without a name is known by its folder (so
/// the same seed still trains byte-equal model files). <paramref name="DefaultAlgorithm"/> (an <c>RLAlgorithmConfig</c>,
/// or null) trains every behavior that does not override it with its own. <paramref name="CheckpointEvery"/>: the real
/// time between the checkpoints of each session; null: only when it ends. <paramref name="LongTermEvery"/>: the training
/// time between those that are never deleted; null: none. <paramref name="From"/>: the run this one goes on from.
/// </summary>
internal sealed record RunSettings(SeedSequence Seeds, long? TotalSteps, string? RunFolder, bool Resumes, RunState State,
    int ProgressEpisodes = 100, bool PrintProgress = false, bool Preflight = false,
    long? Seed = null, string RunName = "", string Scene = "", Resource? DefaultAlgorithm = null, TimeSpan? CheckpointEvery = null,
    int KeepCheckpoints = 5, TimeSpan? LongTermEvery = null, string From = "");
