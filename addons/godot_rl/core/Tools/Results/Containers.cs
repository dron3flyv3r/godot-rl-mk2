using System.Collections.Generic;

namespace GodotRL.Tools;

public sealed record Column(IReadOnlyList<Result> Items) : Result;

public sealed record Row(IReadOnlyList<Result> Items) : Result;

/// <summary>A titled panel.</summary>
public sealed record Card(string Title, Result Body) : Result
{
    public string Hint { get; init; } = "";
}

/// <summary>One card at a time, with a stepper.</summary>
public sealed record Pages(IReadOnlyList<Card> Items) : Result;
