using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using GodotRL.Actions;
using GodotRL.Data;
using GodotRL.Diagnostics;
using GodotRL.Models;
using GodotRL.Observations;
using GodotRL.Tensors;

namespace GodotRL.Tools;

/// <summary>
/// What agents saw, did and earned while a model played a scene, step by step. It never changes, so tools share it, and pictures stay bytes in
/// memory: read a few steps at a time with <see cref="Rows"/>.
/// </summary>
public sealed class Recording
{
    /// <summary>The ending of a recording's file name.</summary>
    public const string Extension = ".rlrec";

    readonly RecordedRanges _ranges;
    readonly RowPacking? _packing;
    readonly Lazy<float[]> _mean;
    readonly int[] _maskStarts;

    Recording(string path, RecordingHeader header, IReadOnlyList<RecordedEpisode> episodes)
    {
        Path = path;
        Scene = header.Scene;
        Source = header.Source;
        Created = header.Created ?? File.GetLastWriteTime(path);
        _ranges = header.Ranges;
        Observations = header.Observations;
        Actions = header.Actions;
        Episodes = episodes;
        Steps = [.. episodes.SelectMany(episode => episode.Steps)];
        _packing = RowPacking.Of(header.Observations);
        _mean = new Lazy<float[]>(ComputeMean);
        _maskStarts = RecordedMask.StartsOf(Actions);
    }

    /// <summary>The same steps with the names, and the actions in the order and units, of a model.</summary>
    Recording(Recording recorded, ModelHeader model, IReadOnlyList<RecordedEpisode> episodes)
    {
        Path = recorded.Path;
        Scene = recorded.Scene;
        Source = recorded.Source;
        Created = recorded.Created;
        _ranges = recorded._ranges;
        Observations = model.Observations;
        Actions = model.Actions;
        Episodes = episodes;
        Steps = [.. episodes.SelectMany(episode => episode.Steps)];
        _packing = recorded._packing;
        _mean = recorded._mean;
        _maskStarts = RecordedMask.StartsOf(Actions);
    }

    public string Path { get; }

    /// <summary>The scene that was played, a <c>res://</c> path.</summary>
    public string Scene { get; }

    /// <summary>The model that played; null when none did.</summary>
    public RecordingSource? Source { get; }

    /// <summary>When it was made, in local time.</summary>
    public DateTime Created { get; }

    public ObservationSpec Observations { get; }
    public ActionSpec Actions { get; }
    public IReadOnlyList<RecordedEpisode> Episodes { get; }

    /// <summary>The steps of all episodes, one episode after the other.</summary>
    public IReadOnlyList<RecordedStep> Steps { get; }

    /// <summary>The mean of every observation value over the recording; computed once, on first use.</summary>
    public IReadOnlyList<float> MeanObservation => _mean.Value;

    /// <summary>What the network saw at these steps: [steps, <see cref="ObservationSpec.TotalSize"/>].</summary>
    public Tensor Rows(IReadOnlyList<RecordedStep> steps)
    {
        ArgumentNullException.ThrowIfNull(steps);
        int width = Observations.TotalSize;
        var rows = Tensor.Zeros(steps.Count, width);
        using var write = rows.OpenWrite();
        for (int i = 0; i < steps.Count; i++) Unpack(steps[i], 0, write.Values.Slice(i * width, width));
        return rows;
    }

    /// <summary>All the network saw at this step, one value after the other.</summary>
    public float[] Observation(RecordedStep step)
    {
        var values = new float[Observations.TotalSize];
        Unpack(step, 0, values);
        return values;
    }

    /// <summary>One input at this step: the values of a picture row by row, channels last, or the numbers of the vector.</summary>
    public float[] Values(RecordedStep step, ObservationKey input)
    {
        var values = new float[Observations.ShapeOf(input).Size];
        Unpack(step, Observations.OffsetOf(input), values);
        return values;
    }

    /// <summary>Whether the recording says from which ranges its values were scaled. An older one does not, and its values can only be shown scaled.</summary>
    public bool KnowsRanges => _ranges.AreKnown;

    /// <summary>
    /// The range a value was scaled from, by its place in <see cref="Observation"/>. Null for one the network sees as the game gave it: a flag, a choice, a picture,
    /// a number without a range.
    /// </summary>
    public GameRange? RangeOf(int value) => _ranges[value];

    /// <summary>Whether this very model played: the same network with the same weights.</summary>
    public bool IsOf(ModelNetwork model)
    {
        ArgumentNullException.ThrowIfNull(model);
        return Source is { } played && model.Fingerprint is { } own && own.SignatureHash == played.SignatureHash && own.WeightsHash == played.WeightsHash;
    }

    /// <summary>
    /// Which choices the agents were allowed to make at these steps, 1 or 0: [steps, mask size] as a head reads it (<see cref="HeadInputs.Mask"/>).
    /// Null when no action is a choice.
    /// </summary>
    public Tensor? Masks(IReadOnlyList<RecordedStep> steps)
    {
        ArgumentNullException.ThrowIfNull(steps);
        int width = Actions.Layout.MaskSize;
        if (width == 0) return null;
        var masks = Tensor.Zeros(steps.Count, width);
        using var write = masks.OpenWrite();
        for (int i = 0; i < steps.Count; i++) RecordedMask.Write(steps[i].Mask, Actions, _maskStarts, write.Values.Slice(i * width, width));
        return masks;
    }

    /// <summary>
    /// This recording as the model reads it: its names for the observations and its actions, in its order and units. Itself when nothing differs. The
    /// names may differ because a sensor or a value was renamed after the training, which changes nothing for the network.
    /// </summary>
    /// <exception cref="ArgumentException">The recording does not fit the model (<see cref="Fits"/>).</exception>
    public Recording ReadBy(ModelNetwork model)
    {
        ArgumentNullException.ThrowIfNull(model);
        var fit = RecordingFit.Of(Observations, Actions, model.Header) ?? throw new ArgumentException("The model reads or does something else than the recorded agents.", nameof(model));
        return fit.ChangesNothing ? this : new Recording(this, model.Header, [.. Episodes.Select(fit.Read)]);
    }

    /// <summary>Whether the model can be asked about these steps. As in the game, the sizes of the observations and the actions decide, not the names of the observations.</summary>
    public bool Fits(ModelNetwork model)
    {
        ArgumentNullException.ThrowIfNull(model);
        return RecordingFit.Of(Observations, Actions, model.Header) is not null;
    }

    /// <summary>At most <paramref name="most"/> steps, evenly spread over the recording.</summary>
    public IReadOnlyList<RecordedStep> Sample(int most)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(most, 1);
        if (Steps.Count <= most) return Steps;
        return [.. Enumerable.Range(0, most).Select(i => Steps[(int)((2L * i + 1) * Steps.Count / (2L * most))])];
    }

    /// <summary>
    /// Reads the file, up to its last whole step when it was cut. Throws a <see cref="DiagnosticException"/> (also written to
    /// <paramref name="diagnostics"/>) when there is nothing to use.
    /// </summary>
    public static Recording Load(string path, DiagnosticList diagnostics) => Load(path, diagnostics, CancellationToken.None);

    /// <inheritdoc cref="Load(string, DiagnosticList)"/>
    public static Recording Load(string path, DiagnosticList diagnostics, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        var found = new DiagnosticList();
        var recording = Read(path, found, cancellation);
        diagnostics.AddRange(found);
        return recording ?? throw new DiagnosticException(found);
    }

    static Recording? Read(string path, DiagnosticList diagnostics, CancellationToken cancellation)
    {
        try
        {
            using var stream = RecordingFile.Open(path);
            if (RecordingHeader.Read(stream, path, diagnostics) is not { } header) return null;
            var episodes = new RecordingReader(stream, header, path, diagnostics).Read(cancellation);
            if (episodes.Count > 0) return new Recording(path, header, episodes);
            diagnostics.Error(RecordingCodes.Empty, path, "It has no whole step.");
        }
        catch (Exception e) when (RecordingFile.IsUnreadable(e))
        {
            diagnostics.Error(RecordingCodes.Unreadable, path, $"The file cannot be read: {e.Message}");
        }
        return null;
    }

    float[] ComputeMean()
    {
        int width = Observations.TotalSize;
        var sum = new double[width];
        var row = new float[width];
        foreach (var step in Steps)
        {
            Unpack(step, 0, row);
            for (int i = 0; i < row.Length; i++) sum[i] += row[i];
        }
        return Array.ConvertAll(sum, value => (float)(value / Steps.Count));
    }

    void Unpack(RecordedStep step, int first, Span<float> values)
    {
        ArgumentNullException.ThrowIfNull(step);
        if (_packing is not null) _packing.Unpack(step.Packed, first, values);
        else MemoryMarshal.Cast<byte, float>(step.Packed).Slice(first, values.Length).CopyTo(values);
    }
}
