using System;
using GodotRL.Discovery;

namespace GodotRL.Tools;

/// <summary>One tool of the toolbox, read from its class by <c>RLToolSource</c>.</summary>
public sealed class RLToolKind : Descriptor
{
    internal RLToolKind(Type toolType, RLToolAttribute attribute, ToolGroup group, ToolSchema schema)
    {
        ToolType = toolType;
        Attribute = attribute;
        Group = group;
        Schema = schema;
    }

    RLToolAttribute Attribute { get; }

    public override string Id => Attribute.Id;
    public override string Label => Attribute.Name ?? ToolType.Name;
    public string Summary => Attribute.Summary ?? "";
    public Type ToolType { get; }
    public ToolGroup Group { get; }
    public ToolSchema Schema { get; }
}
