using System;
using Godot;
using GodotRL.Bridge;
using GodotRL.Diagnostics;

namespace GodotRL.Academy;

/// <summary>
/// The launch request a launcher left on the Academy node (<see cref="RLContract.Launch.Meta"/>, keys
/// <see cref="RLContract.LaunchKeys"/>), read once when the run is configured. Without one the Academy trains (a scene
/// played on its own). The launch mode is an open family on the GDScript side (<c>RLLaunchMode</c>): the request carries
/// the mode's id and what it does (builds sessions, writes a run folder, checks the scene for a number of ticks), so a
/// new mode needs nothing here. <see cref="TimeScale"/>, <see cref="TotalSteps"/> and <see cref="RunsFolder"/> are null
/// unless the launch replaces the Academy's own; <see cref="Workers"/> and <see cref="Recalibrate"/> are the Train menu's
/// Workers pick for this launch (see <c>RouteSetup</c>).
/// </summary>
internal sealed record LaunchSettings(string Mode, bool BuildsSessions, bool WritesRun, int? CheckTicks, string Scene,
    string? ResumeFrom, string? RunName, float? TimeScale, long? TotalSteps, string? RunsFolder, string? WorkerArgs = null,
    int? Workers = null, bool Recalibrate = false)
{
    public const string TrainMode = "train";
    public static readonly DiagnosticCode BadLaunch = new("launch.bad_request", Severity.Error,
        "The launch request names no mode; the scene trains instead.",
        "Start training from the Train menu, which writes a full request.");

    public static readonly LaunchSettings Default = new(TrainMode, true, true, null, "", null, null, null, null, null);

    /// <summary>A scene check: a fixed number of physics ticks with random actions, then every session ends; nothing is written.</summary>
    public bool IsCheck => CheckTicks is not null;

    public static LaunchSettings Read(Node academy, DiagnosticList diagnostics)
    {
        if (!academy.HasMeta(RLContract.Launch.Meta)) return Default;
        var request = academy.GetMeta(RLContract.Launch.Meta).AsGodotDictionary();
        Variant Get(StringName key) => request.TryGetValue(key, out var value) ? value : default;
        bool Has(StringName key) => Get(key).VariantType != Variant.Type.Nil;
        string Text(StringName key) => Has(key) ? Get(key).AsString() : "";
        bool Flag(StringName key, bool fallback) => Has(key) ? Get(key).AsBool() : fallback;
        string mode = Text(RLContract.LaunchKeys.Mode);
        if (mode.Length == 0)
        {
            diagnostics.Error(BadLaunch, academy.Name, "The launch request names no mode; training instead.");
            mode = TrainMode;
        }
        return new LaunchSettings(
            mode,
            Flag(RLContract.LaunchKeys.BuildsSessions, Default.BuildsSessions),
            Flag(RLContract.LaunchKeys.WritesRun, Default.WritesRun),
            Has(RLContract.LaunchKeys.PreflightTicks) ? Math.Max(1, Get(RLContract.LaunchKeys.PreflightTicks).AsInt32()) : null,
            Text(RLContract.LaunchKeys.Scene),
            Text(RLContract.LaunchKeys.ResumeFrom) is { Length: > 0 } resume ? ProjectSettings.GlobalizePath(resume) : null,
            Text(RLContract.LaunchKeys.RunName) is { Length: > 0 } name ? name : null,
            Has(RLContract.LaunchKeys.TimeScale) ? Get(RLContract.LaunchKeys.TimeScale).AsSingle() : null,
            Has(RLContract.LaunchKeys.TotalSteps) ? Get(RLContract.LaunchKeys.TotalSteps).AsInt64() : null,
            Text(RLContract.LaunchKeys.RunsFolder) is { Length: > 0 } runs ? runs : null,
            Text(RLContract.LaunchKeys.Worker) is { Length: > 0 } worker ? worker : null,
            Has(RLContract.LaunchKeys.Workers) ? Get(RLContract.LaunchKeys.Workers).AsInt32() : null,
            Flag(RLContract.LaunchKeys.Recalibrate, false));
    }
}
