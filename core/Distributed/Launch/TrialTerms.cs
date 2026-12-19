using System;

namespace GodotRL.Distributed.Launch;

/// <summary>
/// How a calibration trial worker measures, as the learner's calibration set it: the warm-up and measuring time, the
/// isolation probe's ticks (0: this trial runs no probe) and its time limit, and the heartbeat. Travels in
/// <see cref="WorkerArgs.Trial"/>, so both ends of a trial use the same numbers.
/// </summary>
public sealed record TrialTerms(TimeSpan Warmup, TimeSpan Measure, int IsolationTicks, TimeSpan IsolationTime,
    TimeSpan HeartbeatInterval, TimeSpan HeartbeatTimeout);
