using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq.Expressions;

namespace GodotRL.Tools.BuiltIn;

/// <summary>The panel to choose an episode in, with what a tool shows of it under the buttons.</summary>
static class EpisodeCard
{
    public static Card Of(Recording recording, IReadOnlyList<RecordedEpisode> episodes, RecordedStep step, Expression<Func<int>> option, params IEnumerable<Result> body) =>
        new($"Episode {step.Episode.Number} of {recording.Episodes.Count}", new Column([EpisodeButtons.Of(episodes, option), .. body]))
        {
            Hint = string.Create(CultureInfo.InvariantCulture, $"{step.Episode.Steps.Count:N0} {(step.Episode.Steps.Count == 1 ? "step" : "steps")}"),
        };
}
