using Godot;
using GodotRL.Discovery;
using GodotRL.Seeding;

namespace GodotRL.Bridge;

/// <summary>
/// Every name the GDScript Academy (<c>RLAcademy</c>, rl_academy.gd) and its C# engine (<c>AcademyRunner</c>) use to
/// reach each other, and the model the engine loads when a session ends (its agents then
/// play it through <see cref="RLContract.Core.SetModelOverride"/>).
/// </summary>
[GdMirror("res://addons/godot_rl/runtime/training/academy_contract.gd", Member = "")]
internal static class AcademyContract
{
    /// <summary>The engine the Academy makes its first child.</summary>
    public const string EngineScript = "res://addons/godot_rl/training/Academy/AcademyRunner.cs";

    /// <summary>Engine methods.</summary>
    public static readonly StringName StopTraining = "StopTraining", RequestCheckpoint = "RequestCheckpoint",
        SetTimeScale = "SetTimeScale", IsFinished = "IsFinished", PlayerOf = "PlayerOf";

    /// <summary>Engine signals, each carrying the behavior resource first.</summary>
    public static readonly StringName UpdateFinished = "UpdateFinished", TrainingFinished = "TrainingFinished",
        LessonChanged = "LessonChanged";

    /// <summary>Academy properties the engine reads when the run starts.</summary>
    public static readonly StringName TotalSteps = "total_steps", TimeScale = "time_scale", Seed = "seed",
        RunsFolder = "runs_folder", ProgressEpisodes = "progress_episodes", PrintProgress = "print_progress", DefaultAlgorithm = "default_algorithm",
        CheckpointEvery = "checkpoint_every", KeepCheckpoints = "keep_checkpoints", LongTermEvery = "long_term_every";

    /// <summary>The <see cref="Seed"/> that picks a new seed for every run.</summary>
    public const long RandomSeed = RunSeed.Random;

    /// <summary>The model a session wrote, loaded for its agents: <c>RLModel.load_file(path)</c>, or <c>RLModel.from_bytes(bytes)</c> where no file was written.</summary>
    public const string ModelScript = "res://addons/godot_rl/runtime/inference/rl_model.gd";
    public static readonly StringName ModelLoadFile = "load_file", ModelFromBytes = "from_bytes";
}
