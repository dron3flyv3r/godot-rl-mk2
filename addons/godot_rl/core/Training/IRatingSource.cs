namespace GodotRL.Training;

/// <summary>Knows how strong a session's newest policy is.</summary>
public interface IRatingSource
{
    float Rating { get; }
}
