using System.Collections.Generic;
using Godot;
using GodotRL.Bridge;
using GodotRL.Distributed.Launch;

namespace GodotRL.Training.MultiProcess.Launcher;

/// <summary>
/// The command line of one worker process: engine arguments, the launcher scene, then a launch request in the worker mode
/// (<c>--rl-key=value</c>, as <c>RLLaunchRequest.to_args()</c> writes it) carrying <see cref="WorkerArgs"/> through
/// <see cref="WorkerArgsCodec"/>.
/// </summary>
public static class WorkerCommandLine
{
    public const string LauncherScene = "res://addons/godot_rl/training/Launch/rl_launcher.tscn";

    public static List<string> Build(WorkerLaunchContext context, WorkerArgs args, IReadOnlyList<string> extraArguments, bool headless)
    {
        var line = new List<string>();
        if (headless) line.Add("--headless");
        line.AddRange(["--fixed-fps", context.PhysicsTicksPerSecond.ToString(System.Globalization.CultureInfo.InvariantCulture), "--path", context.Project]);
        line.AddRange(extraArguments);
        line.AddRange([LauncherScene, "--"]);
        line.Add(Request(RLContract.LaunchKeys.Mode, Variant.From(new StringName(WorkerLaunchMode.Worker))));
        line.Add(Request(RLContract.LaunchKeys.Scene, context.Scene));
        line.Add(Request(RLContract.LaunchKeys.Worker, WorkerArgsCodec.Encode(args)));
        return line;
    }

    static string Request(StringName key, Variant value) => $"--rl-{key.ToString().Replace('_', '-')}={GD.VarToStr(value)}";
}
