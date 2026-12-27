using System.Collections.Generic;
using System.Threading;
using GodotRL.Observations;

namespace GodotRL.Tools.BuiltIn;

/// <summary>Steps explained for one method and action. Each is worked out once, so a run that was stopped goes on where it was. Only what the page needs is kept.</summary>
abstract class ExplainedSteps(AttributionMethod method, ExplainedOutput output, IReadOnlyList<ObservationKey> inputs, Recording recording, EpisodeMemory memory, StepStore store)
{
    public AttributionMethod Method => method;

    /// <summary>How many values are kept of a step.</summary>
    public abstract int ValuesPerStep { get; }

    public KeptStep? Known(RecordedStep step) => store.Known(this, step);

    public void Explain(RecordedStep step, CancellationToken cancellation)
    {
        if (Known(step) is not null) return;
        var request = AttributionRequest.At(output, inputs[0], recording, step, memory.Before(step, cancellation), cancellation: cancellation);
        store.Keep(this, step, new KeptStep(Keep(step, CheckedMethod.Explain(method, request, inputs)), request.Output.Choice));
    }

    /// <summary>What the page needs of the numbers a method gave for each input.</summary>
    protected abstract float[] Keep(RecordedStep step, IReadOnlyList<float[]> explained);
}
