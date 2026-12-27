using System;
using System.Collections.Generic;
using System.Threading;
using GodotRL.Observations;

namespace GodotRL.Tools;

/// <summary>Every step of an episode explained, each with the memory the model had there.</summary>
public sealed record EpisodeAttribution(RecordedEpisode Episode, ObservationKey Input, IReadOnlyList<StepAttribution> Steps)
{
    public static EpisodeAttribution Of(AttributionMethod method, ExplainedOutput output, ObservationKey input, Recording recording, RecordedEpisode episode,
                                        Action<double>? progress = null, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(episode);
        return new EpisodeAttribution(episode, input, StepAttributions.Of(method, output, input, recording, episode.Steps, progress, cancellation));
    }
}
