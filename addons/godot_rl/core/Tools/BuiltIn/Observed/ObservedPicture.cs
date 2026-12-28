using GodotRL.Tensors;

namespace GodotRL.Tools.BuiltIn;

/// <summary>One picture the agent saw: a camera's, or the cells of a grid.</summary>
public sealed record ObservedPicture(int Place, string Name) : Observed(Place, Name, Name)
{
    /// <summary>[height, width, channels].</summary>
    public required Shape Shape { get; init; }

    /// <summary>It was the same in every step.</summary>
    public required bool NeverChanged { get; init; }
}
