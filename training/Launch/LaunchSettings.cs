using System;
using Godot;
using GodotRL.Bridge;
using GodotRL.Diagnostics;

namespace GodotRL.Academy;

/// <summary>
/// The launch request a launcher left on the Academy node (<see cref="RLContract.Launch.Meta"/>, keys
/// <see cref="RLContract.LaunchKeys"/>), read once when the run is configured. Without one the Academy trains (a scene
/// played on its own). <see cref="TimeScale"/> and <see cref="TotalSteps"/> are null unless the launch replaces the
/// Academy's own, and so is <see cref="RunsFolder"/>.
/// </summary>
internal sealed record LaunchSettings(LaunchMode Mode, string Scene, string? ResumeFrom, string? RunName, int PreflightTicks,
    float? TimeScale, long? TotalSteps, string? RunsFolder)
{
    public const int DefaultPreflightTicks = 200;
    public static readonly DiagnosticCode BadLaunch = new("launch.bad_request");

    public static readonly LaunchSettings Default = new(LaunchMode.Train, "", null, null, DefaultPreflightTicks, null, null, null);

    public bool IsPreflight => Mode == LaunchMode.Preflight;
    /// <summary>Play: no session is built and nothing is written; the agents play their behaviors' own sources.</summary>
    public bool IsPlay => Mode == LaunchMode.Play;
    /// <summary>Only a training run writes a run folder (and may resume one).</summary>
    public bool WritesRun => Mode == LaunchMode.Train;

    public static LaunchSettings Read(Node academy, DiagnosticList diagnostics)
    {
        if (!academy.HasMeta(RLContract.Launch.Meta)) return Default;
        var request = academy.GetMeta(RLContract.Launch.Meta).AsGodotDictionary();
        Variant Get(StringName key) => request.TryGetValue(key, out var value) ? value : default;
        string Text(StringName key) => Get(key).VariantType == Variant.Type.Nil ? "" : Get(key).AsString();
        int mode = Get(RLContract.LaunchKeys.Mode).AsInt32();
        if (!Enum.IsDefined((LaunchMode)mode))
        {
            diagnostics.Error(BadLaunch, academy.Name, $"Launch mode {mode} is not one of {string.Join(", ", Enum.GetNames<LaunchMode>())}; training instead.");
            mode = (int)LaunchMode.Train;
        }
        var ticks = Get(RLContract.LaunchKeys.PreflightTicks);
        return new LaunchSettings(
            (LaunchMode)mode,
            Text(RLContract.LaunchKeys.Scene),
            Text(RLContract.LaunchKeys.ResumeFrom) is { Length: > 0 } resume ? ProjectSettings.GlobalizePath(resume) : null,
            Text(RLContract.LaunchKeys.RunName) is { Length: > 0 } name ? name : null,
            ticks.VariantType == Variant.Type.Nil ? DefaultPreflightTicks : Math.Max(1, ticks.AsInt32()),
            Get(RLContract.LaunchKeys.TimeScale) is { VariantType: not Variant.Type.Nil } scale ? scale.AsSingle() : null,
            Get(RLContract.LaunchKeys.TotalSteps) is { VariantType: not Variant.Type.Nil } steps ? steps.AsInt64() : null,
            Text(RLContract.LaunchKeys.RunsFolder) is { Length: > 0 } runs ? runs : null);
    }
}
