using System;
using System.Collections.Generic;
using GodotRL.Distributed.Messages;
using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Sync;

/// <summary>
/// Values decided where training happens (local or learner) and read where the scene runs (local, workers, the learner's
/// preview). A value changes only at a version boundary, <see cref="ApplyPending"/>: published or received values wait
/// until then, and watchers run there, so every fragment is made under one known set of values. In one process the
/// boundary is every tick; a learner applies before it sends the next weights, a worker when it receives them. The end
/// of a run is a boundary too: a learner applies and sends once more before its <c>Stop</c>, a worker applies when that
/// <c>Stop</c> arrives, and one process applies when a session ends, so a value published after the last update is
/// never lost.
/// <para>The everyday level is <see cref="Publish{T}"/>, <see cref="Watch{T}"/> and <see cref="TryGet{T}"/>; the wire level
/// (<see cref="WriteAll"/>, <see cref="ReadAll"/>, <see cref="Receive"/>, <see cref="TakeChanges"/>) is what the routes use.
/// A value received before its key is used here is kept as bytes and decoded on first use.</para>
/// </summary>
public sealed class SyncedValues
{
    readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);
    readonly List<Entry> _order = new();
    readonly WireBuffer _scratch = new();
    readonly Queue<(string Key, byte[] Value, int Version)> _received = new();
    long _taken;

    public SyncedValues(ProcessRole role) => Role = role;

    public ProcessRole Role { get; }

    /// <summary>Sets <paramref name="key"/> from the next boundary on. Only where training happens: a worker throws.</summary>
    public void Publish<T>(SyncedKey<T> key, T value)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (Role == ProcessRole.Worker)
            throw new InvalidOperationException($"'{key.Name}' is published where training happens (local or learner), not on a worker.");
        var entry = Typed(key);
        entry.SetPending(value, entry.Version + 1);
    }

    /// <summary>Calls <paramref name="watcher"/> at every boundary that changes <paramref name="key"/>, and now when it has a value. Dispose to stop.</summary>
    public IDisposable Watch<T>(SyncedKey<T> key, Action<T> watcher)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(watcher);
        var entry = Typed(key);
        entry.Watchers.Add(watcher);
        if (entry.HasValue) watcher(entry.Value);
        return new Subscription<T>(entry, watcher);
    }

    /// <summary>The value as of the last boundary.</summary>
    public bool TryGet<T>(SyncedKey<T> key, out T value)
    {
        ArgumentNullException.ThrowIfNull(key);
        var entry = Typed(key);
        value = entry.Value;
        return entry.HasValue;
    }

    /// <summary>The boundary: every pending value takes effect and its watchers run, in the order the keys were first seen.</summary>
    public void ApplyPending() => ApplyPending(ReceivedCount);

    /// <summary>The values received so far. Weights remember it, so that a start applies what was sent before them and not what came after.</summary>
    public long ReceivedCount => _taken + _received.Count;

    /// <summary>The boundary of the weights that arrived after <paramref name="received"/> values: later ones wait for theirs.</summary>
    public void ApplyPending(long received)
    {
        for (; _taken < received && _received.TryDequeue(out var next); _taken++) Untyped(next.Key).SetPendingBytes(next.Value, next.Version);
        for (int i = 0; i < _order.Count; i++) _order[i].Apply();
    }

    /// <summary>Every value as of the last boundary (a <see cref="Welcome"/>'s block): u16 count, then name, version, value blob.</summary>
    public void WriteAll(WireBuffer buffer)
    {
        int count = 0;
        foreach (var entry in _order)
            if (entry.HasAny) count++;
        buffer.WriteU16(checked((ushort)count));
        foreach (var entry in _order)
        {
            if (!entry.HasAny) continue;
            buffer.WriteString(entry.Name);
            buffer.WriteI32(entry.Version);
            int begun = buffer.BeginBlob();
            entry.WriteValue(buffer);
            buffer.EndBlob(begun);
        }
    }

    /// <summary>Reads a <see cref="WriteAll"/> block; the values take effect at the next boundary.</summary>
    public void ReadAll(ReadOnlyMemory<byte> block)
    {
        if (block.IsEmpty) return;
        var reader = new WireReader(block);
        int count = reader.ReadU16();
        for (int i = 0; i < count; i++)
        {
            string name = reader.ReadString();
            int version = reader.ReadI32();
            Untyped(name).SetPendingBytes(reader.ReadBlob().Span, version);
        }
        reader.ExpectEnd();
    }

    /// <summary>One value from the learner; it takes effect at the boundary of the weights sent after it.</summary>
    public void Receive(in Synced message) => _received.Enqueue((message.Key, message.Value.ToArray(), message.Version));

    /// <summary>Hands each value changed by a boundary since the last call to <paramref name="send"/> (the learner sends them before the next weights).</summary>
    public void TakeChanges(Action<Synced> send)
    {
        ArgumentNullException.ThrowIfNull(send);
        foreach (var entry in _order)
        {
            if (!entry.Changed) continue;
            entry.Changed = false;
            _scratch.Clear();
            entry.WriteValue(_scratch);
            send(new Synced(entry.Name, entry.Version, _scratch.WrittenMemory));
        }
    }

    Entry<T> Typed<T>(SyncedKey<T> key)
    {
        if (_entries.TryGetValue(key.Name, out var found))
        {
            if (found is Entry<T> typed) return typed;
            if (found is not RawEntry raw)
                throw new InvalidOperationException($"Synced key '{key.Name}' is used with two value types.");
            var upgraded = new Entry<T>(key.Name, key.Codec);
            raw.MoveInto(upgraded);
            Replace(raw, upgraded);
            return upgraded;
        }
        var entry = new Entry<T>(key.Name, key.Codec);
        Add(entry);
        return entry;
    }

    Entry Untyped(string name)
    {
        if (_entries.TryGetValue(name, out var found)) return found;
        var raw = new RawEntry(name);
        Add(raw);
        return raw;
    }

    void Add(Entry entry)
    {
        _entries[entry.Name] = entry;
        _order.Add(entry);
    }

    void Replace(Entry old, Entry replacement)
    {
        _entries[old.Name] = replacement;
        _order[_order.IndexOf(old)] = replacement;
    }

    abstract class Entry(string name)
    {
        public string Name { get; } = name;
        public int Version { get; protected set; }
        /// <summary>Changed by a boundary since the last <see cref="TakeChanges"/>.</summary>
        public bool Changed { get; set; }
        public abstract bool HasValue { get; }
        /// <summary>A value, typed or still as bytes.</summary>
        public abstract bool HasAny { get; }
        public abstract void Apply();
        public abstract void WriteValue(WireBuffer buffer);
        public abstract void SetPendingBytes(ReadOnlySpan<byte> bytes, int version);
    }

    sealed class Entry<T>(string name, ISyncCodec<T> codec) : Entry(name)
    {
        T _pending = default!;
        int _pendingVersion;
        bool _hasPending;
        bool _hasValue;

        public T Value { get; private set; } = default!;
        public List<Action<T>> Watchers { get; } = new();
        public override bool HasValue => _hasValue;
        public override bool HasAny => _hasValue;

        public void SetPending(T value, int version)
        {
            _pending = value;
            _pendingVersion = version;
            _hasPending = true;
        }

        public override void SetPendingBytes(ReadOnlySpan<byte> bytes, int version)
        {
            var reader = new WireReader(bytes.ToArray());
            var value = codec.Read(ref reader);
            reader.ExpectEnd();
            SetPending(value, version);
        }

        public override void Apply()
        {
            if (!_hasPending) return;
            _hasPending = false;
            Value = _pending;
            Version = _pendingVersion;
            _hasValue = true;
            Changed = true;
            for (int i = 0; i < Watchers.Count; i++) Watchers[i](Value);
        }

        public override void WriteValue(WireBuffer buffer) => codec.Write(buffer, Value);

        /// <summary>Takes a raw entry's state: its applied bytes become the value, its pending bytes stay pending.</summary>
        public void Take(byte[]? applied, int appliedVersion, byte[]? pending, int pendingVersion)
        {
            if (applied is not null)
            {
                SetPendingBytes(applied, appliedVersion);
                Apply();
                Changed = false;
            }
            if (pending is not null) SetPendingBytes(pending, pendingVersion);
        }
    }

    /// <summary>A value received before its key was used here: kept as bytes until then.</summary>
    sealed class RawEntry(string name) : Entry(name)
    {
        byte[]? _applied;
        byte[]? _pending;
        int _pendingVersion;

        public override bool HasValue => false;
        public override bool HasAny => _applied is not null;

        public override void SetPendingBytes(ReadOnlySpan<byte> bytes, int version)
        {
            _pending = bytes.ToArray();
            _pendingVersion = version;
        }

        public override void Apply()
        {
            if (_pending is null) return;
            _applied = _pending;
            Version = _pendingVersion;
            _pending = null;
            Changed = true;
        }

        public override void WriteValue(WireBuffer buffer) => buffer.WriteRaw(_applied);

        public void MoveInto<T>(Entry<T> typed) => typed.Take(_applied, Version, _pending, _pendingVersion);
    }

    sealed class Subscription<T>(Entry<T> entry, Action<T> watcher) : IDisposable
    {
        public void Dispose() => entry.Watchers.Remove(watcher);
    }
}
