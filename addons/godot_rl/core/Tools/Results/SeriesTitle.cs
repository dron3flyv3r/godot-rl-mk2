namespace GodotRL.Tools;

/// <summary>The name of one of the things a page compares, beside its colour: that of the bar and the range at the same place in <see cref="BarGroups"/> and <see cref="Ranges"/>.</summary>
/// <param name="Place">From 0.</param>
public sealed record SeriesTitle(int Place, string Name) : Result;
