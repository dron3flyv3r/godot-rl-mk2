namespace GodotRL.Distributed.Launch;

/// <summary>How a worker process exits.</summary>
public static class WorkerExitCode
{
    /// <summary>Stopped by the learner.</summary>
    public const int Stopped = 0;
    /// <summary>An error (the learner went away, the scene failed).</summary>
    public const int Error = 1;
    /// <summary>Refused by the learner (protocol, build or signature mismatch); restarting it would not help.</summary>
    public const int Refused = 3;
}
