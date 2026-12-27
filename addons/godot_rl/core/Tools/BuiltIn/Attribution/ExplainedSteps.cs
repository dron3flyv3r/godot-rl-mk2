using System.Collections.Generic;
using System.Linq;
using System.Threading;
using GodotRL.Observations;

namespace GodotRL.Tools.BuiltIn;

/// <summary>Steps explained for one method, action and input. Each is worked out once, so a run that was stopped goes on where it was.</summary>
sealed class ExplainedSteps(AttributionMethod method, ExplainedOutput output, ObservationKey input, Recording recording, EpisodeMemory memory)
{
    /// <summary>About 128 MB; the ones explained first go first.</summary>
    const int MostValues = 1 << 25;

    readonly Dictionary<RecordedStep, StepAttribution> _known = [];
    readonly Queue<RecordedStep> _oldest = [];

    public ObservationKey Input => input;

    public StepAttribution? Known(RecordedStep step) => _known.GetValueOrDefault(step);

    public StepAttribution At(RecordedStep step, CancellationToken cancellation)
    {
        if (Known(step) is { } known) return known;
        var request = AttributionRequest.At(output, input, recording, step, memory.Before(step, cancellation), cancellation: cancellation);
        var explained = new StepAttribution(step, request.Output, method.Explain(request));
        if ((long)(_known.Count + 1) * explained.Values.Length > MostValues) _known.Remove(_oldest.Dequeue());
        _oldest.Enqueue(step);
        return _known[step] = explained;
    }
}
