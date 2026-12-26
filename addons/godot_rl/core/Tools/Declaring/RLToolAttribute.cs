using System;

namespace GodotRL.Tools;

/// <summary>
/// <c>[RLTool("lab.dead_units")]</c> on an <see cref="RLTool"/>: the class is a tool of the Tools tab. Nothing else registers it.
/// Outside GodotRL the id has a dotted owner.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class RLToolAttribute(string id) : Attribute
{
    public string Id { get; } = id;
    public string? Name { get; set; }
    public string? Summary { get; set; }
    /// <summary>A <see cref="ToolGroup"/> class; the toolbox lists the tool under it.</summary>
    public Type? Group { get; set; }
}
