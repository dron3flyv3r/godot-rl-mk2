using System;
using GodotRL.Keys;

namespace GodotRL.Distributed.Sync;

/// <summary>
/// Typed name of a value decided where training happens and read where the scene runs (<c>curriculum/lesson</c>,
/// <c>lab.selfplay/learning_side</c>). Declared once as <c>static readonly</c> beside the module that publishes it,
/// with the codec that carries its values.
/// </summary>
public sealed class SyncedKey<T> : Key
{
    public SyncedKey(string name, ISyncCodec<T> codec, string? label = null) : base(name, label)
    {
        ArgumentNullException.ThrowIfNull(codec);
        Codec = codec;
    }

    public ISyncCodec<T> Codec { get; }
}
