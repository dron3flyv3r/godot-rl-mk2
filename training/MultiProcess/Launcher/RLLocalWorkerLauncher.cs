using Godot;
using GodotRL.Distributed.Launch;
using GodotRL.Training.MultiProcess.Launcher;

namespace GodotRL;

/// <summary>Starts workers on this machine: the same Godot binary and project, headless, in the worker launch mode.</summary>
[GlobalClass]
public partial class RLLocalWorkerLauncher : RLWorkerLauncher
{
    /// <summary>The Godot binary to run; empty runs the one that runs the learner.</summary>
    [Export(PropertyHint.GlobalFile, "*")]
    public string Executable { get; set; } = "";

    /// <summary>Engine arguments added to every worker's command line (before the scene).</summary>
    [Export] public string[] ExtraArguments { get; set; } = [];

    protected internal override IWorkerLauncher CreateLauncher(WorkerLaunchContext context) =>
        new LocalWorkerLauncher(context, Executable.Length > 0 ? Executable : OS.GetExecutablePath(), ExtraArguments);
}
