namespace GodotRL.Tools;

/// <summary>One thing an input or option can be set to. <see cref="Key"/> is stable: saved, and sent by the editor.</summary>
public sealed record ToolCandidate(string Key, string Label);
