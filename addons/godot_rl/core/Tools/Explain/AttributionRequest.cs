using System;
using System.Collections.Generic;
using System.Threading;
using GodotRL.Observations;
using GodotRL.Tensors;

namespace GodotRL.Tools;

/// <summary>One question for an <see cref="AttributionMethod"/>: what each value of one input did for the output at one observation.</summary>
public sealed class AttributionRequest
{
    public required ExplainedOutput Output { get; init; }

    /// <summary>The input to explain. The others stay as they are observed, or go along when the method moves the whole observation.</summary>
    public required ObservationKey Input { get; init; }

    /// <summary>All the network saw: [1, values].</summary>
    public required Tensor Observation { get; init; }

    /// <summary>What it usually sees, to compare with: [1, values].</summary>
    public required Tensor Baseline { get; init; }

    /// <summary>What the model remembered, [1, state]; null for a model without memory. It is held fixed.</summary>
    public Tensor? Memory { get; init; }

    public CancellationToken Cancellation { get; init; }

    /// <summary>Told how much is done, 0 to 1.</summary>
    public Action<double>? Progress { get; init; }

    public Shape Shape => Output.Model.Header.Observations.ShapeOf(Input);

    /// <summary>The input's place in an observation.</summary>
    public ValueRange Range => new(Output.Model.Header.Observations.OffsetOf(Input), Shape.Size);

    /// <summary>The same question about another input.</summary>
    public AttributionRequest For(ObservationKey input) => input == Input ? this : new()
    {
        Output = Output, Input = input, Observation = Observation, Baseline = Baseline, Memory = Memory, Cancellation = Cancellation, Progress = Progress,
    };

    /// <summary>A recorded step against the recording's mean observation, with the step's own choice. The recording is one the model reads as it is (<see cref="Recording.ReadBy"/>).</summary>
    public static AttributionRequest At(ExplainedOutput output, ObservationKey input, Recording recording, RecordedStep step, Tensor? memory = null,
                                        Action<double>? progress = null, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(recording);
        return new AttributionRequest
        {
            Output = output.At(step, recording, memory),
            Input = input,
            Observation = recording.Rows([step]),
            Baseline = Tensor.From([.. recording.MeanObservation], 1, recording.Observations.TotalSize),
            Memory = memory,
            Progress = progress,
            Cancellation = cancellation,
        };
    }

    /// <summary><see cref="ExplainedOutput.Values"/> for any rows of observations, each with the step's memory. Stops when the request is cancelled.</summary>
    public Tensor Run(Tensor observations)
    {
        ArgumentNullException.ThrowIfNull(observations);
        Cancellation.ThrowIfCancellationRequested();
        return Output.Values(Output.Model.Pass(observations, Memory?.BroadcastTo(observations.SizeOf(0), Memory.SizeOf(1))).Parameters);
    }

    /// <summary>The most rows to run at once: many small ones, few pictures, so a pass stays within a few dozen megabytes.</summary>
    public int MostRows => RowBatches.MostRows(Observation.SizeOf(1));
}
