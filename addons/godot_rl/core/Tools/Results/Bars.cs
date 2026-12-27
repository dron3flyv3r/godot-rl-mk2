using System.Collections.Generic;
using GodotRL.Keys;

namespace GodotRL.Tools;

/// <summary>A bar for each label.</summary>
public sealed record Bars(IReadOnlyList<string> Labels, IReadOnlyList<float> Values, MetricFormat Format = MetricFormat.Number) : Result
{
    /// <summary>A second text for each label, such as the value a bar explains.</summary>
    public IReadOnlyList<string> Notes { get; init; } = [];
    /// <summary>The title over the labels.</summary>
    public string LabelTitle { get; init; } = "";
    /// <summary>The title over the notes.</summary>
    public string NoteTitle { get; init; } = "";
    /// <summary>Puts zero in the middle, with a colour for each side and these titles over them. Null draws all bars in one colour, zero where the values put it.</summary>
    public SideTitles? Sides { get; init; }
}
