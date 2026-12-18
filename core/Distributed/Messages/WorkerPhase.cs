namespace GodotRL.Distributed.Messages;

/// <summary>What a worker is doing, as its heartbeat and the Live page's Workers section say.</summary>
public enum WorkerPhase : byte
{
    /// <summary>Spawned, not yet welcomed.</summary>
    Starting = 0,
    /// <summary>Synchronous: taking steps for the current round.</summary>
    Collecting = 1,
    /// <summary>Synchronous: its fragment is sent; waiting for the next weights.</summary>
    Waiting = 2,
    /// <summary>Asynchronous: sending steps as it takes them.</summary>
    Streaming = 3,
    /// <summary>Playing evaluation episodes.</summary>
    Evaluating = 4,
    /// <summary>Lost and being started again.</summary>
    Restarting = 5,
    /// <summary>Lost past its restarts; no longer part of the run.</summary>
    GaveUp = 6,
    /// <summary>Stopped by the learner.</summary>
    Stopped = 7,
}
