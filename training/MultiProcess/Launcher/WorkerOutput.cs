using System;
using System.Collections.Generic;
using GodotRL.Distributed.Launch;

namespace GodotRL.Training.MultiProcess.Launcher;

/// <summary>
/// The lines the workers print, forwarded to one writer as <c>worker n: …</c> (the learner's own output reaches the editor's
/// Output panel). Whoever owns the main thread calls <see cref="Pump"/> once per frame; a worker that ended is dropped on the first
/// pump that finds nothing more to print.
/// </summary>
public sealed class WorkerOutput(Action<string> write)
{
    readonly object _lock = new();
    readonly List<IWorkerProcess> _processes = new();

    public void Watch(IWorkerProcess process)
    {
        lock (_lock) _processes.Add(process);
    }

    public void Pump()
    {
        lock (_lock)
            for (int i = _processes.Count - 1; i >= 0; i--)
            {
                var process = _processes[i];
                bool printed = false;
                while (process.TryReadLine(out string line))
                {
                    write($"worker {process.Worker}: {line}");
                    printed = true;
                }
                if (!process.IsRunning && !printed) _processes.RemoveAt(i);
            }
    }
}
