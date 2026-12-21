namespace GodotRL.Distributed.Launch;

/// <summary>
/// Seam: starts worker processes. The built-in launches this machine's Godot headless; a cluster launcher (SSH, a job
/// queue) is new files. Workers always connect to the learner, so a launcher only needs to start the process.
/// </summary>
public interface IWorkerLauncher
{
    /// <summary>Whether it can start workers that render (<see cref="WorkerArgs.NeedsRendering"/>).</summary>
    bool CanRender { get; }
    IWorkerProcess Launch(WorkerArgs args);
}
