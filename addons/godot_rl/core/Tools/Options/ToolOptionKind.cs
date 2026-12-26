using System;
using System.Collections.Generic;
using System.Text.Json;
using GodotRL.Discovery;

namespace GodotRL.Tools;

/// <summary>
/// How options of one type are shown, checked and stored. A new kind of option is one class deriving from <see cref="ToolOptionKind{T}"/>.
/// </summary>
public abstract class ToolOptionKind : Descriptor
{
    public abstract Type ValueType { get; }
    public abstract ToolOptionControl Control { get; }

    internal abstract IReadOnlyList<ToolCandidate> CandidatesOf(ToolOptionContext context);
    internal abstract JsonElement WriteValue(object value);
    internal abstract bool TryReadValue(JsonElement json, ToolOptionContext context, out object? value);
}

public abstract class ToolOptionKind<T> : ToolOptionKind where T : notnull
{
    public sealed override Type ValueType => typeof(T);

    /// <summary>For <see cref="ToolOptionControl.Choice"/>: what can be chosen now.</summary>
    public virtual IReadOnlyList<ToolCandidate> Candidates(ToolOptionContext context) => [];

    /// <summary>The value as saved and as sent to the page; for a choice, its candidate's key.</summary>
    public abstract JsonElement Write(T value);

    /// <summary>False when the value no longer fits (a layer the chosen model lacks).</summary>
    public abstract bool TryRead(JsonElement json, ToolOptionContext context, out T? value);

    internal sealed override IReadOnlyList<ToolCandidate> CandidatesOf(ToolOptionContext context) => Candidates(context);
    internal sealed override JsonElement WriteValue(object value) => Write((T)value);

    internal sealed override bool TryReadValue(JsonElement json, ToolOptionContext context, out object? value)
    {
        bool read = TryRead(json, context, out var typed);
        value = typed;
        return read;
    }
}
