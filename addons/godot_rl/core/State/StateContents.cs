namespace GodotRL.State;

/// <summary>How much of the state a <see cref="StateWriter"/> takes down.</summary>
public enum StateContents : byte
{
    Everything,
    /// <summary>All but stored experience, which can be collected again and may be far larger than the rest.</summary>
    WithoutExperience,
}
