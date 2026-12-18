using Godot;
using GodotRL.Distributed.Launch;
using GodotRL.Training.MultiProcess.Launcher;

namespace GodotRL;

/// <summary>
/// How a learner starts its workers, as an Inspector resource (<c>RLMultiProcess.Launcher</c>). A new launcher (SSH, a job
/// queue) is a new leaf that builds an <see cref="IWorkerLauncher"/>; empty on the node means <see cref="RLLocalWorkerLauncher"/>.
/// </summary>
[GlobalClass]
public abstract partial class RLWorkerLauncher : Resource
{
    protected internal abstract IWorkerLauncher CreateLauncher(WorkerLaunchContext context);
}
