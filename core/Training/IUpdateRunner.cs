using System;

namespace GodotRL.Training;

/// <summary>
/// Seam: where a session's <c>Trainer.Update()</c> runs. <see cref="InlineUpdateRunner"/> (one process: the update must
/// end before steps go on) or a background runner (a learner, which collects nothing, so its scene keeps ticking). The
/// session starts an update, then asks for its end each tick; everything after the update (callbacks, metrics, files)
/// runs on the main thread when it ends. One runner per session.
/// </summary>
public interface IUpdateRunner : IDisposable
{
    /// <summary>An update started and has not been completed yet.</summary>
    bool IsRunning { get; }
    void Start(ITrainer trainer);
    /// <summary>
    /// True once the started update ended: its result, or the exception it threw. Each update is completed once.
    /// </summary>
    bool TryComplete(out UpdateInfo info, out Exception? error);
    /// <summary>Blocks until the started update ended (a session finishing while it runs).</summary>
    void Wait();
}
