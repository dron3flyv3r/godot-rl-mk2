using System.Collections.Generic;
using GodotRL.Diagnostics;

namespace GodotRL.Tools;

public enum ToolPhase : byte
{
    /// <summary>An input is missing or <see cref="RLTool.Check"/> said no; <see cref="ToolState.Reason"/> says why.</summary>
    Unavailable,
    Loading,
    Running,
    /// <summary>An action runs: options and inputs are locked.</summary>
    Acting,
    Done,
    Failed,
}

/// <summary>A tool page at one moment. Immutable, so any thread may read it. <see cref="Version"/> grows with every change.</summary>
public sealed record ToolState(long Version, ToolPhase Phase)
{
    public string Reason { get; init; } = "";
    /// <summary>The required input that has no value, while that is why the tool is unavailable.</summary>
    public ToolInputEntry? MissingInput { get; init; }
    public double Fraction { get; init; }
    public string ProgressText { get; init; } = "";
    /// <summary>The last result shown; it stays while the tool runs again and when that run fails. Null when the inputs are missing or could not be loaded.</summary>
    public ResultTree? Shown { get; init; }
    /// <summary>What the tool works on; it stays while others load. Null before the first are loaded and when they are missing, refused by the tool or could not be loaded.</summary>
    public ToolInputs? Inputs { get; init; }
    /// <summary>The <see cref="ToolInputs.Opening"/> of the inputs <see cref="Shown"/> was made from.</summary>
    public int ShownOpening { get; init; }
    /// <summary>What the last action showed; null after the next one starts.</summary>
    public ResultTree? ActionShown { get; init; }
    public Result? Result => Shown?.Result;
    public Result? ActionResult => ActionShown?.Result;
    public IReadOnlyList<Diagnostic> Problems { get; init; } = [];
}
