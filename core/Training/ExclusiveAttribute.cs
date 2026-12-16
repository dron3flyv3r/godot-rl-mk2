using System;

namespace GodotRL.Training;

/// <summary>Marks a single-answer interface: two callbacks or modules answering it is a diagnostic.</summary>
[AttributeUsage(AttributeTargets.Interface)]
public sealed class ExclusiveAttribute(string what, ExclusiveScope scope = ExclusiveScope.Behavior) : Attribute
{
    public string What { get; } = what;
    public ExclusiveScope Scope { get; } = scope;
}
