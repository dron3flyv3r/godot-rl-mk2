using System.Collections.Generic;

namespace GodotRL.Tools;

/// <summary>What the page is open on: a run, a model, or the runs shown in the Charts tab. Absolute paths.</summary>
public sealed record ToolSubject(string? RunFolder = null, string? ModelPath = null)
{
    public IReadOnlyList<string> ShownRuns { get; init; } = [];

    /// <summary>The folder that holds the runs: what tools save about a model that is not in a run goes there.</summary>
    public string? RunsFolder { get; init; }
}
