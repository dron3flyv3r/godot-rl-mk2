using System;
using System.Diagnostics;
using GodotRL.Distributed.Launch;

namespace GodotRL.Training.MultiProcess.Launcher;

/// <summary>
/// Starts workers as headless Godot processes of this machine. It cannot start workers that render (no sensor needs one
/// yet): such a request is refused, so the learner can report it, instead of opening windows nobody asked for.
/// </summary>
public sealed class LocalWorkerLauncher(WorkerLaunchContext context, string executable, string[] extraArguments) : IWorkerLauncher
{
    public bool CanRender => false;

    public IWorkerProcess Launch(WorkerArgs args)
    {
        ArgumentNullException.ThrowIfNull(args);
        if (args.NeedsRendering && !CanRender)
            throw new InvalidOperationException("This launcher starts headless workers only, and the worker needs rendering.");
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (string argument in WorkerCommandLine.Build(context, args, extraArguments, headless: !args.NeedsRendering))
            start.ArgumentList.Add(argument);
        var process = Process.Start(start) ?? throw new InvalidOperationException($"'{executable}' did not start.");
        return new LocalWorkerProcess(args.Worker, process);
    }
}
