using GodotRL.Discovery;

namespace GodotRL.Tools;

/// <summary>A heading of the toolbox. A new group is a new class.</summary>
public abstract class ToolGroup : Descriptor
{
    /// <summary>Lower comes first.</summary>
    public virtual int Order => 100;
}

public sealed class Inspect : ToolGroup
{
    public override string Id => "inspect";
    public override string Label => "Inspect";
    public override int Order => 10;
}

public sealed class Explain : ToolGroup
{
    public override string Id => "explain";
    public override string Label => "Explain";
    public override int Order => 20;
}

public sealed class Compare : ToolGroup
{
    public override string Id => "compare";
    public override string Label => "Compare";
    public override int Order => 30;
}

public sealed class Export : ToolGroup
{
    public override string Id => "export";
    public override string Label => "Export";
    public override int Order => 40;
}

/// <summary>Where a tool without a <see cref="RLToolAttribute.Group"/> goes.</summary>
public sealed class Other : ToolGroup
{
    public override string Id => "other";
    public override string Label => "Other";
    public override int Order => 1000;
}
