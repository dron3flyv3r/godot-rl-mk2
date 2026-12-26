using System;
using System.Collections.Generic;
using GodotRL.Discovery;

namespace GodotRL.Tools;

/// <summary>
/// How inputs of one type are found, picked and loaded. A new kind of input is one class deriving from <see cref="ToolInputKind{T}"/>.
/// </summary>
public abstract class ToolInputKind : Descriptor
{
    public abstract Type ValueType { get; }

    /// <summary>False for a service or for what follows from the subject: the page shows no picker.</summary>
    public virtual bool HasPicker => true;

    /// <summary>False when a loaded value belongs to the tool it was loaded for, so no other tool may get it.</summary>
    public virtual bool IsShared => true;

    /// <summary>What the subject offers, the best choice first.</summary>
    public abstract IReadOnlyList<ToolCandidate> Candidates(ToolSubject subject);

    /// <summary>Why there are no candidates, as the user reads it.</summary>
    public abstract string NoneReason(ToolSubject subject);

    /// <summary>Changes when the loaded value is out of date (a file's time and length); a cheap look, no loading.</summary>
    public abstract string Stamp(ToolCandidate candidate, ToolSubject subject);

    internal abstract object LoadValue(ToolCandidate candidate, ToolLoadContext context);
}

public abstract class ToolInputKind<T> : ToolInputKind where T : class
{
    public sealed override Type ValueType => typeof(T);

    /// <summary>On a background thread. The value is shared between tools (see <see cref="ToolInputKind.IsShared"/>), so it must not change.</summary>
    public abstract T Load(ToolCandidate candidate, ToolLoadContext context);

    internal sealed override object LoadValue(ToolCandidate candidate, ToolLoadContext context) => Load(candidate, context);
}
