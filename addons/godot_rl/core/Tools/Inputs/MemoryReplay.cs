using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using GodotRL.Tensors;

namespace GodotRL.Tools;

/// <summary>Plays recorded episodes from their start to know what a model remembered at a step. Episodes go side by side, one step of each in a pass.</summary>
internal sealed class MemoryReplay(ModelNetwork model, Recording recording)
{
    const int EpisodesAtOnce = 64;

    readonly int _size = model.Network.StateSize;
    readonly TensorArena _arena = new();

    public Tensor Before(IReadOnlyList<RecordedStep> steps, CancellationToken cancellation)
    {
        var states = Tensor.Zeros(steps.Count, _size);
        using var write = states.OpenWrite();
        var wanted = steps.Select((step, row) => (Step: step, Row: row)).GroupBy(want => want.Step.Episode)
            .Select(group => new Wanted(group.Key, [.. group.OrderBy(want => want.Step.Number)]))
            .OrderByDescending(episode => episode.Last);
        foreach (var episodes in wanted.Chunk(EpisodesAtOnce)) Play(episodes, write.Values, cancellation);
        return states;
    }

    /// <summary>The steps of one episode somebody asks for, in order, with the row each one's state goes to.</summary>
    sealed class Wanted(RecordedEpisode episode, (RecordedStep Step, int Row)[] steps)
    {
        int _next;

        public RecordedEpisode Episode => episode;
        public int Last => steps[^1].Step.Number;

        public void Take(int number, ReadOnlySpan<float> state, Span<float> rows)
        {
            for (; _next < steps.Length && steps[_next].Step.Number == number; _next++) state.CopyTo(rows[(steps[_next].Row * state.Length)..]);
        }
    }

    /// <param name="episodes">The one that is needed longest first, so those still playing are always the first ones.</param>
    void Play(Wanted[] episodes, Span<float> rows, CancellationToken cancellation)
    {
        var memory = new float[episodes.Length * _size];
        int playing = episodes.Length;
        for (int number = 1; ; number++)
        {
            for (int e = 0; e < playing; e++) episodes[e].Take(number, memory.AsSpan(e * _size, _size), rows);
            while (playing > 0 && episodes[playing - 1].Last <= number) playing--;
            if (playing == 0) return;
            cancellation.ThrowIfCancellationRequested();
            using var scope = _arena.Begin();
            using var noGrad = Autograd.NoGrad();
            var now = recording.Rows([.. episodes.Take(playing).Select(episode => episode.Episode.Steps[number - 1])]);
            model.Pass(now, Tensor.From(memory.AsSpan(0, playing * _size), playing, _size)).NextMemory!.CopyTo(memory);
        }
    }
}
