using System;
using System.Collections.Generic;
using GodotRL.Models;
using GodotRL.State;

namespace GodotRL.SelfPlay;

/// <summary>The saved line-ups of one line-up, oldest first. An entry keeps its slot for as long as it is in the pool.</summary>
public sealed class OpponentPool(LineUp lineUp, int size) : IStateful
{
    readonly List<Entry> _entries = new();
    int _nextId;

    public LineUp LineUp { get; } = lineUp;
    public int Size { get; private set; } = size >= 1 ? size : throw new ArgumentOutOfRangeException(nameof(size), size, "A pool holds at least one line-up.");
    public int Count => _entries.Count;

    public PoolEntry this[int index] => new(_entries[index].Saved.Id, _entries[index].Rating, _entries[index].Step);
    public SavedLineUp SavedAt(int index) => _entries[index].Saved;

    /// <summary>A smaller pool keeps its newest entries.</summary>
    public void Resize(int size)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(size, 1);
        Size = size;
        if (_entries.Count > size) _entries.RemoveRange(0, _entries.Count - size);
    }

    /// <summary>The slot an entry is sent under: a new entry takes the slot of the one it replaces.</summary>
    public int SlotOf(int id) => id % Size;

    public SavedLineUp Add(IReadOnlyList<ModelFile> models, float rating, long step)
    {
        var saved = new SavedLineUp(_nextId++, LineUp, models);
        if (_entries.Count == Size) _entries.RemoveAt(0);
        _entries.Add(new Entry(saved, rating, step));
        return saved;
    }

    public float? RatingOf(int id) => Find(id)?.Rating;

    public void ChangeRating(int id, float change)
    {
        if (Find(id) is { } entry) entry.Rating += change;
    }

    Entry? Find(int id)
    {
        foreach (var entry in _entries)
            if (entry.Saved.Id == id) return entry;
        return null;
    }

    public void Save(StateWriter w)
    {
        ArgumentNullException.ThrowIfNull(w);
        w.Long("next_id", _nextId);
        w.Long("count", _entries.Count);
        for (int i = 0; i < _entries.Count; i++)
        {
            var (entry, child) = (_entries[i], w.Child($"entry_{i}"));
            child.Long("id", entry.Saved.Id);
            child.Long("step", entry.Step);
            child.Floats("rating", [entry.Rating]);
            for (int m = 0; m < entry.Saved.Models.Count; m++) child.Bytes($"model_{m}", entry.Saved.Models[m].ToBytes());
        }
    }

    public void Load(StateReader r)
    {
        ArgumentNullException.ThrowIfNull(r);
        _entries.Clear();
        _nextId = (int)r.Long("next_id");
        int count = (int)r.Long("count");
        for (int i = 0; i < count; i++)
        {
            var child = r.Child($"entry_{i}");
            var models = new ModelFile[LineUp.Behaviors.Count];
            for (int m = 0; m < models.Length; m++) models[m] = SavedLineUp.ModelOf(child.Bytes($"model_{m}"));
            _entries.Add(new Entry(new SavedLineUp((int)child.Long("id"), LineUp, models), child.Floats("rating")[0], child.Long("step")));
        }
    }

    sealed class Entry(SavedLineUp saved, float rating, long step)
    {
        public SavedLineUp Saved { get; } = saved;
        public float Rating { get; set; } = rating;
        public long Step { get; } = step;
    }
}
