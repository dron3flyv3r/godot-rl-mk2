using System;

namespace GodotRL.Tools;

/// <summary>
/// On an <see cref="InputAttribute"/> property: offers only part of what its kind finds, and says why nothing is left. It looks before anything is
/// loaded, so the toolbox shows the reason too. A new filter is one class.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public abstract class InputFilterAttribute : Attribute
{
    /// <summary>A quick look, without loading. True for one it cannot judge: loading it then says what is wrong.</summary>
    public abstract bool Takes(ToolCandidate candidate, ToolSubject subject);

    /// <summary>Why nothing is offered when the filter left all out.</summary>
    public abstract string Reason { get; }
}
