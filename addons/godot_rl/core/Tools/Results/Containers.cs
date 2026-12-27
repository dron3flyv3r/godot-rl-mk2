using System.Collections.Generic;

namespace GodotRL.Tools;

public sealed record Column(IReadOnlyList<Result> Items) : Result;

/// <summary>Results beside each other; on a narrow page the last ones go under the first.</summary>
public sealed record Row(IReadOnlyList<Result> Items) : Result
{
    /// <summary>How wide each is beside the others, such as 3 and 2; empty for all alike.</summary>
    public IReadOnlyList<float> Shares { get; init; } = [];
}


/// <summary>A titled panel.</summary>
public sealed record Card(string Title, Result Body) : Result
{
    public string Hint { get; init; } = "";
}

/// <summary>One card at a time, with a stepper.</summary>
public sealed record Pages(IReadOnlyList<Card> Items) : Result;
