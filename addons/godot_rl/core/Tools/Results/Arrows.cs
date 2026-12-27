using System.Collections.Generic;

namespace GodotRL.Tools;

/// <summary>A direction and how far: an action of two values. <paramref name="Y"/> points down, as in Godot's 2D.</summary>
/// <param name="Tone">Its colour: the accent for <see cref="TextTone.Normal"/>.</param>
public sealed record Arrow(string Label, float X, float Y, TextTone Tone = TextTone.Normal);

/// <summary>Arrows from one middle, with their labels and numbers beside them. The first is drawn over the others.</summary>
public sealed record Arrows(IReadOnlyList<Arrow> Items) : Result
{
    /// <summary>The length that reaches the rim, so arrows of several results compare; null for the longest of these.</summary>
    public float? Reach { get; init; }
    /// <summary><see cref="Arrow.Y"/> points up, as forward does on a map.</summary>
    public bool YIsUp { get; init; }
}
