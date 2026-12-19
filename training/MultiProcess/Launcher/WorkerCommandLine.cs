using System.Collections.Generic;
using System.Globalization;
using Godot;
using GodotRL.Bridge;
using GodotRL.Distributed.Launch;

namespace GodotRL.MultiProcess.Launcher;

/// <summary>
/// The command line of one worker process: engine arguments, the launcher scene, then a launch request in the worker mode
/// carrying <see cref="WorkerArgs"/> through <see cref="WorkerArgsCodec"/>. The request's own arguments
/// (<c>--rl-key=value</c>) are written by the GDScript request itself (<c>RLLaunchRequest.worker_args()</c>), the one
/// encoder its reader (<c>from_args()</c>) pairs with, so the two languages cannot drift apart.
/// </summary>
public static class WorkerCommandLine
{
    public const string LauncherScene = "res://addons/godot_rl/training/Launch/rl_launcher.tscn";

    public static List<string> Build(WorkerLaunchContext context, WorkerArgs args, IReadOnlyList<string> extraArguments, bool headless)
    {
        var line = new List<string>();
        if (headless) line.Add("--headless");
        line.AddRange(["--fixed-fps", context.PhysicsTicksPerSecond.ToString(CultureInfo.InvariantCulture), "--path", context.Project]);
        line.AddRange(extraArguments);
        line.AddRange([LauncherScene, "--"]);
        line.AddRange(Request(context.Scene, WorkerArgsCodec.Encode(args)));
        return line;
    }

    /// <summary>The worker's launch request as <c>RLLaunchRequest.worker_args(scene, worker)</c> writes it.</summary>
    static string[] Request(string scene, string worker) =>
        GD.Load<Script>(RLContract.Launch.Script).Call(RLContract.Launch.WorkerArgs, scene, worker).AsStringArray();
}
