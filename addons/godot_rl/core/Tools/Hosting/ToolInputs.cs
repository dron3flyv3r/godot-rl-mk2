using System.Collections.Generic;

namespace GodotRL.Tools;

/// <summary>The loaded inputs of an open tool, each as the tool's own property holds it. Immutable, so any thread may read it.</summary>
public sealed class ToolInputs
{
    readonly IReadOnlyDictionary<string, object?> _values;

    internal ToolInputs(int opening, IReadOnlyDictionary<string, object?> values, IReadOnlyList<object> loaded)
    {
        Opening = opening;
        _values = values;
        Loaded = loaded;
    }

    /// <summary>Another number when other inputs were loaded; the same when a followed one only grew.</summary>
    public int Opening { get; }

    /// <summary>Null for an optional input without a value.</summary>
    public object? this[ToolInputEntry input] => _values[input.Name];

    /// <summary>As <see cref="ToolOptionContext.Inputs"/> lists them.</summary>
    internal IReadOnlyList<object> Loaded { get; }
}
