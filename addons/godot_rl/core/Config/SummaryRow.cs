namespace GodotRL.Config;

/// <summary>One line of a run's summary: a setting's label and its value in words (<c>Learning rate</c>, <c>0.0003 → 0</c>).</summary>
public readonly record struct SummaryRow(string Label, string Value);
