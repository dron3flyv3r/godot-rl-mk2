using System;

namespace GodotRL.Distributed.Launch;

/// <summary>A started worker, as its launcher sees it. Never blocks.</summary>
public interface IWorkerProcess : IDisposable
{
    int Worker { get; }
    bool IsRunning { get; }
    /// <summary>Null while it runs (see <see cref="WorkerExitCode"/>).</summary>
    int? ExitCode { get; }
    /// <summary>The next line it printed (standard output or errors), for the editor's Output prefixed "worker n".</summary>
    bool TryReadLine(out string line);
    void Kill();
}
