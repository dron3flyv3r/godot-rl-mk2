namespace GodotRL.Distributed.Launch;

/// <summary>
/// What a worker process needs to join a run: where the learner listens, the run's token, its worker id and seed, how
/// many game copies it runs, whether it must render, the run's id and its role (<see cref="ProcessRole.Worker"/>, or
/// <see cref="ProcessRole.Calibrate"/> for a calibration trial, which also gets its <see cref="Trial"/> terms). Travels on
/// the command line through <see cref="WorkerArgsCodec"/>, the one place that writes and reads it.
/// </summary>
public sealed record WorkerArgs(string LearnerEndpoint, string Token, int Worker, long Seed, int Copies, string RunId,
    bool NeedsRendering = false, ProcessRole Role = ProcessRole.Worker)
{
    /// <summary>How a calibration trial measures; null for a run's worker (and a trial then uses the defaults).</summary>
    public TrialTerms? Trial { get; init; }
}
