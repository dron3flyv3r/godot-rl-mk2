using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.Observations;

namespace GodotRL.Tools.BuiltIn;

/// <summary>All number inputs explained, one after the other as <see cref="ModelNumbers"/> has them. The pictures beside them take part in the shares over the recording.</summary>
sealed class ExplainedNumbers : ExplainedSteps
{
    readonly int _numberInputs;

    public ExplainedNumbers(AttributionMethod method, ExplainedOutput output, ModelNumbers numbers, IReadOnlyList<ObservationKey> pictures, Recording recording, EpisodeMemory memory, StepStore store)
        : base(method, output, [.. numbers.Inputs, .. pictures.Where(method.Fits)], recording, memory, store)
    {
        _numberInputs = numbers.Inputs.Count;
        ValuesPerStep = numbers.Inputs.Sum(input => recording.Observations.ShapeOf(input).Size);
        ObservationKey[] counted = [.. pictures.Where(method.Fits)];
        CountsAllPictures = counted.Length == pictures.Count;
        OverTheRecording = new RecordingTally(recording.Sample(MeanAttribution.UsualSteps), ValuesPerStep, counted);
    }

    public override int ValuesPerStep { get; }

    /// <summary>False when the method cannot explain one of the pictures, so the shares are among the numbers only.</summary>
    public bool CountsAllPictures { get; }

    public RecordingTally OverTheRecording { get; }

    protected override float[] Keep(RecordedStep step, IReadOnlyList<float[]> explained)
    {
        float[] numbers = [.. explained.Take(_numberInputs).SelectMany(values => values)];
        OverTheRecording.Count(step, numbers, [.. explained.Skip(_numberInputs).Select(values => values.Sum(value => (double)MathF.Abs(value)))]);
        return numbers;
    }
}
