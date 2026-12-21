using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace GodotRL.NN;

/// <summary>A growable list of child modules, keyed <c>0</c>, <c>1</c>, … under the owning field's name.</summary>
public sealed class ModuleList<T> : Module, IReadOnlyList<T> where T : Module
{
    readonly List<T> _items = new();

    public ModuleList() { }

    public ModuleList(IEnumerable<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        foreach (var item in items) Add(item);
    }

    public void Add(T module)
    {
        AddChild(_items.Count.ToString(CultureInfo.InvariantCulture), module);
        _items.Add(module);
    }

    public T this[int index] => _items[index];
    public int Count => _items.Count;
    public IEnumerator<T> GetEnumerator() => _items.GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>Child modules by key (<c>heads.q</c>).</summary>
public sealed class ModuleDict<T> : Module, IReadOnlyDictionary<string, T> where T : Module
{
    readonly Dictionary<string, T> _items = new(StringComparer.Ordinal);
    readonly List<string> _order = new();

    public void Add(string key, T module)
    {
        AddChild(key, module);
        _items.Add(key, module);
        _order.Add(key);
    }

    public T this[string key] => _items[key];
    /// <summary>Keys in insertion order.</summary>
    public IEnumerable<string> Keys => _order;
    public IEnumerable<T> Values
    {
        get
        {
            foreach (var key in _order) yield return _items[key];
        }
    }

    public int Count => _items.Count;
    public bool ContainsKey(string key) => _items.ContainsKey(key);
    public bool TryGetValue(string key, [MaybeNullWhen(false)] out T value) => _items.TryGetValue(key, out value);

    public IEnumerator<KeyValuePair<string, T>> GetEnumerator()
    {
        foreach (var key in _order) yield return new(key, _items[key]);
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
