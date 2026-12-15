using System;
using System.Collections;
using System.Collections.Generic;

namespace GodotRL.NN;

/// <summary>A growable list of child modules, keyed <c>0</c>, <c>1</c>, … under the owning field's name.</summary>
public sealed class ModuleList<T> : Module, IReadOnlyList<T> where T : Module
{
    public ModuleList() { }
    public ModuleList(IEnumerable<T> items) => throw new NotImplementedException();

    public void Add(T module) => throw new NotImplementedException();
    public T this[int index] => throw new NotImplementedException();
    public int Count => throw new NotImplementedException();
    public IEnumerator<T> GetEnumerator() => throw new NotImplementedException();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>Child modules by key (<c>heads.q</c>).</summary>
public sealed class ModuleDict<T> : Module, IReadOnlyDictionary<string, T> where T : Module
{
    public void Add(string key, T module) => throw new NotImplementedException();
    public T this[string key] => throw new NotImplementedException();
    public IEnumerable<string> Keys => throw new NotImplementedException();
    public IEnumerable<T> Values => throw new NotImplementedException();
    public int Count => throw new NotImplementedException();
    public bool ContainsKey(string key) => throw new NotImplementedException();
    public bool TryGetValue(string key, [System.Diagnostics.CodeAnalysis.MaybeNullWhen(false)] out T value) => throw new NotImplementedException();
    public IEnumerator<KeyValuePair<string, T>> GetEnumerator() => throw new NotImplementedException();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
