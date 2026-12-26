using System.Collections.Generic;

namespace GodotRL.Tools;

/// <summary>What the page is open on: a run, a model, or the runs shown in the Charts tab. Absolute paths.</summary>
public sealed record ToolSubject(string? RunFolder = null, string? ModelPath = null)
{
    public IReadOnlyList<string> ShownRuns { get; init; } = [];
}
