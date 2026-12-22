using Godot;
using GodotRL.Distributed.Launch;
using GodotRL.MultiProcess.Launcher;

namespace GodotRL;

/// <summary>Starts workers on this machine: the same Godot and project, headless. What runs when <c>Launcher</c> is empty.</summary>
[GlobalClass]
public partial class RLLocalWorkerLauncher : RLWorkerLauncher
{
    /// <summary>The Godot program workers run; empty uses the one that runs the learner.</summary>
    [Export(PropertyHint.GlobalFile, "*")]
    public string Executable { get; set; } = "";

    /// <summary>Extra Godot command line arguments for every worker, such as <c>--verbose</c>.</summary>
    [Export] public string[] ExtraArguments { get; set; } = [];

    protected internal override IWorkerLauncher CreateLauncher(WorkerLaunchContext context) =>
        new LocalWorkerLauncher(context, Executable.Length > 0 ? Executable : OS.GetExecutablePath(), ExtraArguments);
}
