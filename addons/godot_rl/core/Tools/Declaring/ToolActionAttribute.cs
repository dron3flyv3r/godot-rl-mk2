using System;

namespace GodotRL.Tools;

/// <summary>
/// A button of the tool, on a <c>Task Method(ToolRun run)</c>. The only place a tool may have side effects (write files, start games).
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class ToolActionAttribute(string label) : Attribute
{
    public string Label { get; } = label;
}
