using System;
using System.Collections.Generic;
using System.Threading;
using GodotRL.Observations;

namespace GodotRL.Tools;

/// <summary>Any steps of a recording explained one after the other.</summary>
internal static class StepAttributions
{
    public static IReadOnlyList<StepAttribution> Of(AttributionMethod method, ExplainedOutput output, ObservationKey input, Recording recording,
                                                    IReadOnlyList<RecordedStep> steps, Action<double>? progress, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(recording);
        var memory = output.Model.MemoryBefore(steps, recording, cancellation);
        var found = new StepAttribution[steps.Count];
        for (int i = 0; i < found.Length; i++)
        {
            cancellation.ThrowIfCancellationRequested();
            int done = i;
            var request = AttributionRequest.At(output, input, recording, steps[i], memory?.TakeRows([i]), part => progress?.Invoke((done + part) / found.Length), cancellation);
            found[i] = new StepAttribution(steps[i], request.Output, CheckedMethod.Explain(method, request, [input])[0]);
            progress?.Invoke((i + 1.0) / found.Length);
        }
        return found;
    }
}
