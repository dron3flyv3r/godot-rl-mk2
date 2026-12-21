using System;
using System.Collections.Generic;
using GodotRL.Keys;
using GodotRL.NN.Tracing;

namespace GodotRL.NN.Networks;

/// <summary>The heads a network's <c>heads()</c> makes itself, by <see cref="Head"/>. A head the algorithm needs and the map lacks is <c>network.missing_head</c>.</summary>
public sealed class HeadMap
{
    readonly Dictionary<Head, Symbol> _heads = new();

    public IReadOnlyDictionary<Head, Symbol> Heads => _heads;

    public Symbol this[Head head]
    {
        get => _heads[head];
        set => Set(head, value);
    }

    public HeadMap Set(Head head, Symbol value)
    {
        ArgumentNullException.ThrowIfNull(head);
        ArgumentNullException.ThrowIfNull(value);
        _heads[head] = value;
        return this;
    }
}
