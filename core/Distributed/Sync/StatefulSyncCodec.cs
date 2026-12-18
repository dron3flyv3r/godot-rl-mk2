using System;
using GodotRL.State;

namespace GodotRL.Distributed.Sync;

/// <summary>
/// Carries an <see cref="IStateful"/> value by its own <see cref="IStateful.Save"/> and <see cref="IStateful.Load"/>: the
/// receiving side makes a fresh one with <c>create</c> and loads it, so the value's type needs no codec of its own.
/// </summary>
public sealed class StatefulSyncCodec<T> : StateBlobCodec<T> where T : IStateful
{
    readonly Func<T> _create;

    public StatefulSyncCodec(Func<T> create)
    {
        ArgumentNullException.ThrowIfNull(create);
        _create = create;
    }

    protected override void Save(StateWriter w, T value)
    {
        ArgumentNullException.ThrowIfNull(value);
        value.Save(w);
    }

    protected override T Load(StateReader r)
    {
        var value = _create();
        value.Load(r);
        return value;
    }
}
