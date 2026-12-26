using System;

namespace GodotRL.Tools;

/// <summary>
/// What the tool works on, chosen and loaded by the host through the property type's <see cref="ToolInputKind"/>. A nullable property is
/// optional; an <c>IReadOnlyList&lt;T&gt;</c> takes several.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class InputAttribute : Attribute
{
    /// <summary>Run the tool again when the input grows (a live run's metrics).</summary>
    public bool Follow { get; set; }
}
