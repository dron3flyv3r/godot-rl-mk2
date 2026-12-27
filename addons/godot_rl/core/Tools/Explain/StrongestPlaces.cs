using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using GodotRL.Tensors;

namespace GodotRL.Tools;

/// <summary>Where a filter answered: the step, the cell of its answer, the answer, and the part of the picture it looked at (null when that is not one patch of one picture).</summary>
public sealed record StrongPlace(RecordedStep Step, int Row, int Column, float Answer, PicturePatch? Patch);

/// <summary>Where in a recording each filter of a layer answered most strongly, for or against: the best places, each from another episode.</summary>
public sealed class StrongestPlaces
{
    public const int UsualPlaces = 4, UsualSteps = 2000;

    readonly StrongPlace[][] _places;

    StrongestPlaces(LayerRef layer, StrongPlace[][] places) => (Layer, _places) = (layer, places);

    public LayerRef Layer { get; }

    /// <summary>The filter's places, the strongest first; fewer than asked for when the recording has fewer episodes.</summary>
    public IReadOnlyList<StrongPlace> Of(int filter) => _places[filter];

    /// <summary>Looks at at most <paramref name="most"/> steps, evenly spread.</summary>
    public static StrongestPlaces In(Recording recording, ModelNetwork model, LayerRef layer, int places = UsualPlaces, int most = UsualSteps,
                                     Action<double>? progress = null, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(recording);
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(layer);
        int filters = model.UnitsOf(layer);
        bool remembers = GraphPaths.ReadsMemory(model.Header.Graph, layer.Id);
        var best = new BestOfEpisodes(filters);
        var steps = recording.Sample(most);
        var arena = new TensorArena();
        using var noGrad = Autograd.NoGrad();
        int done = 0;
        foreach (var batch in steps.Chunk(RowBatches.MostRows(recording.Observations.TotalSize)))
        {
            cancellation.ThrowIfCancellationRequested();
            var memory = remembers ? model.MemoryBefore(batch, recording, cancellation) : null;
            using (arena.Begin())
            {
                var answers = model.Pass(recording.Rows(batch), memory).Of(layer);
                int columns = answers.Rank == 4 ? answers.SizeOf(2) : 1, perStep = answers.Size / batch.Length;
                for (int i = 0; i < batch.Length; i++) best.Look(batch[i], answers.Read().Slice(i * perStep, perStep), columns);
            }
            progress?.Invoke((double)(done += batch.Length) / steps.Count);
        }
        var field = ReceptiveField.Of(model, layer);
        return new StrongestPlaces(layer, [.. best.Take(places).Select(found => found.Select(at => at with { Patch = field?.At(at.Row, at.Column) }).ToArray())]);
    }

    sealed class BestOfEpisodes(int filters)
    {
        readonly Dictionary<RecordedEpisode, StrongPlace?[]> _best = [];

        public void Look(RecordedStep step, ReadOnlySpan<float> answers, int columns)
        {
            if (!_best.TryGetValue(step.Episode, out var best)) _best[step.Episode] = best = new StrongPlace?[filters];
            for (int filter = 0; filter < filters; filter++)
            {
                int strongest = filter;
                for (int i = filter; i < answers.Length; i += filters)
                    if (MathF.Abs(answers[i]) > MathF.Abs(answers[strongest])) strongest = i;
                if (best[filter] is { } known && MathF.Abs(known.Answer) >= MathF.Abs(answers[strongest])) continue;
                int cell = strongest / filters;
                best[filter] = new StrongPlace(step, cell / columns, cell % columns, answers[strongest], null);
            }
        }

        public IEnumerable<IEnumerable<StrongPlace>> Take(int places) =>
            Enumerable.Range(0, filters).Select(filter => _best.Values.Select(best => best[filter]!).OrderByDescending(place => MathF.Abs(place.Answer)).Take(places));
    }
}
