using Godot;
using GodotRL.Seeding;

namespace GodotRL.Academy;

/// <summary>
/// What every session of a run shares. <paramref name="RunFolder"/> (null: nothing written) holds one folder per
/// behavior and <paramref name="State"/>, written at every checkpoint; <paramref name="Resumes"/>: each behavior's
/// folder resumes from its newest checkpoint. <paramref name="StopAtReward"/> (null: none) ends a session once its
/// recent <paramref name="ProgressEpisodes"/> episodes average it. <paramref name="Preflight"/>: every session runs as a
/// preflight (a throwaway check, nothing written). <paramref name="Seed"/>, <paramref name="RunName"/> and
/// <paramref name="Scene"/> describe the run in each session's run.json; a run without a name is known by its folder (so
/// the same seed still trains byte-equal model files). <paramref name="DefaultAlgorithm"/> (an <c>RLAlgorithmConfig</c>,
/// or null) trains every behavior that does not override it with its own.
/// </summary>
internal sealed record RunSettings(SeedSequence Seeds, long? TotalSteps, string? RunFolder, bool Resumes, RunState State,
    float? StopAtReward = null, int ProgressEpisodes = 100, bool PrintProgress = false, bool Preflight = false,
    long? Seed = null, string RunName = "", string Scene = "", Resource? DefaultAlgorithm = null);
