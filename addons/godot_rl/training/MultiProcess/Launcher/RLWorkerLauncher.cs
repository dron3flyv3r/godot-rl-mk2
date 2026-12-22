using Godot;
using GodotRL.Distributed.Launch;
using GodotRL.MultiProcess.Launcher;

namespace GodotRL;

/// <summary>
/// How workers are started: the <c>Launcher</c> resource of <c>RLMultiProcess</c>. Subclass it to start them your own way.
/// <para>A new launcher (SSH, a job queue) is a new leaf that builds an <see cref="IWorkerLauncher"/>; empty on the node
/// means <see cref="RLLocalWorkerLauncher"/>.</para>
/// </summary>
[GlobalClass]
public abstract partial class RLWorkerLauncher : Resource
{
    /// <summary>Return the <c>IWorkerLauncher</c> that starts this run's workers. The context says which scene, project and physics rate to run.</summary>
    protected internal abstract IWorkerLauncher CreateLauncher(WorkerLaunchContext context);
}
