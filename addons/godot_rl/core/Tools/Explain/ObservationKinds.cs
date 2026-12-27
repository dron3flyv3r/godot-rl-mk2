using GodotRL.Observations;

namespace GodotRL.Tools;

/// <summary>What a network input is to somebody who looks at it.</summary>
public static class ObservationKinds
{
    /// <summary>A grid of [height, width, channels]: a camera's image, or cells. Everything else is a row of numbers.</summary>
    public static bool IsPicture(ObservationKey input) => input?.DeclaredShape is { Rank: 3 };
}
