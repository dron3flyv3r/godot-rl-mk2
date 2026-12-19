using GodotRL.Distributed.Calibration;

namespace GodotRL.MultiProcess.Calibration;

/// <summary>An agent as the <see cref="CopyProbe"/> knows it: the key of its scripted actions and its track (null outside copy 0).</summary>
internal sealed record ProbedAgent(ulong Key, CopyTrack? Track);
