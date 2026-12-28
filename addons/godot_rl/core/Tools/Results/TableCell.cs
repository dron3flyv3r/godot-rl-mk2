using GodotRL.Keys;

namespace GodotRL.Tools;

/// <summary>A cell of a <see cref="Table"/> that reads or looks different from a plain value: 0.67 as "67%", or in the colour of a warning. It sorts by its value.</summary>
/// <param name="Value">What a plain cell could be; null is an empty cell.</param>
public sealed record TableCell(object? Value, TextTone Tone = TextTone.Normal, MetricFormat Format = MetricFormat.Number);
