using System;

namespace GodotRL.Training;

/// <summary>
/// Seam: where a session's <c>Trainer.Update()</c> runs, made by the session's route
/// (<see cref="IUpdateRoute.CreateUpdateRunner"/>). <see cref="InlineUpdateRunner"/> (one process: the update must end
/// before steps go on), a background runner (a learner, which collects nothing, so its scene keeps ticking), or
/// <see cref="RemoteUpdateRunner"/> (a worker: its learner updates, never this process). The session starts an update,
/// then asks for its end each tick; everything after the update (callbacks, metrics, files) runs on the main thread when
/// it ends. One runner per session.
/// </summary>
public interface IUpdateRunner : IDisposable
{
    /// <summary>
    /// False when the session's updates run in another process (<see cref="RemoteUpdateRunner"/>): the session then never
    /// starts one here, however its steps are driven.
    /// </summary>
    bool UpdatesLocally => true;
    /// <summary>An update started and has not been completed yet.</summary>
    bool IsRunning { get; }
    /// <summary>The started update has ended and waits to be completed: <see cref="TryComplete"/> would return true.</summary>
    bool HasEnded => IsRunning;
    void Start(ITrainer trainer);
    /// <summary>
    /// True once the started update ended: its result, or the exception it threw. Each update is completed once.
    /// </summary>
    bool TryComplete(out UpdateInfo info, out Exception? error);
    /// <summary>Blocks until the started update ended (a session finishing while it runs).</summary>
    void Wait();
}
