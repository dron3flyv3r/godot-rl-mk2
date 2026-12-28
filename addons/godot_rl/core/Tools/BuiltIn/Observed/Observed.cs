namespace GodotRL.Tools.BuiltIn;

/// <summary>A row of the Observations page: what a recording holds of one value, or of one picture.</summary>
/// <param name="Place">Where it starts in a whole <see cref="Recording.Observation"/>; what a click on its row chooses.</param>
/// <param name="Name">"velocity/0".</param>
/// <param name="Observation">What it belongs to: "velocity".</param>
public abstract record Observed(int Place, string Name, string Observation)
{
    /// <summary>In how many steps it was seen.</summary>
    public required int Steps { get; init; }

    /// <summary>Whether the model that played brings each value to a scale of its own; null when the recording does not say.</summary>
    public bool? IsScaledByModel { get; init; }
}
