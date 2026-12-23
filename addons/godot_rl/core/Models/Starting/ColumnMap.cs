using System;
using System.Collections.Generic;
using System.Linq;

namespace GodotRL.Models.Starting;

/// <summary>Where each value a layer reads now came from in the model's layer: its place there, or -1 for a new one.</summary>
internal sealed class ColumnMap
{
    readonly int[] _from;

    ColumnMap(int[] from, IReadOnlyList<string> @new, IReadOnlyList<string> dropped)
    {
        _from = from;
        New = @new;
        Dropped = dropped;
    }

    public IReadOnlyList<string> New { get; }
    public IReadOnlyList<string> Dropped { get; }
    public int Count => _from.Length;

    public static ColumnMap Between(string[] saved, string[] today)
    {
        var places = new Dictionary<string, Queue<int>>(StringComparer.Ordinal);
        for (int i = 0; i < saved.Length; i++)
        {
            if (!places.TryGetValue(saved[i], out var at)) places[saved[i]] = at = new Queue<int>();
            at.Enqueue(i);
        }
        var from = new int[today.Length];
        var added = new List<string>();
        for (int i = 0; i < today.Length; i++)
        {
            if (places.TryGetValue(today[i], out var at) && at.TryDequeue(out int place)) from[i] = place;
            else
            {
                from[i] = -1;
                added.Add(today[i]);
            }
        }
        return new ColumnMap(from, added, places.Where(p => p.Value.Count > 0).Select(p => p.Key).ToArray());
    }

    /// <summary>A linear layer's weights <c>[in, out]</c> for today's inputs; a new input has no influence yet.</summary>
    public float[] Weights(ReadOnlySpan<float> saved, int outputs)
    {
        var weights = new float[_from.Length * outputs];
        for (int i = 0; i < _from.Length; i++)
            if (_from[i] >= 0) saved.Slice(_from[i] * outputs, outputs).CopyTo(weights.AsSpan(i * outputs, outputs));
        return weights;
    }
}
