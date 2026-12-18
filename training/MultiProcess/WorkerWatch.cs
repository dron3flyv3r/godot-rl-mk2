using System;
using System.Collections.Generic;
using GodotRL.Distributed.Messages;
using GodotRL.Distributed.Status;

namespace GodotRL.Training.MultiProcess;

/// <summary>Turns changes in the workers' phases into "joined" and "lost" events, once each. Allocates only when an event happens.</summary>
public sealed class WorkerWatch(Action<int> joined, Action<int, string> lost)
{
    readonly Dictionary<int, WorkerPhase> _phases = new();

    public void Update(IReadOnlyList<WorkerState> workers)
    {
        for (int i = 0; i < workers.Count; i++)
        {
            var worker = workers[i];
            bool known = _phases.TryGetValue(worker.Id, out var before);
            if (known && before == worker.Phase) continue;
            _phases[worker.Id] = worker.Phase;
            if (worker.Phase == WorkerPhase.Restarting)
                lost(worker.Id, $"restarting ({worker.Restarts} of {worker.MaxRestarts} restarts used)");
            else if (worker.Phase == WorkerPhase.GaveUp)
                lost(worker.Id, $"gave up after {worker.Restarts} restarts");
            else if (worker.Phase != WorkerPhase.Starting && (!known || before is WorkerPhase.Starting or WorkerPhase.Restarting))
                joined(worker.Id);
        }
    }
}
