using System.Text.Json;

namespace GodotRL.Training.Session;

/// <summary>
/// A named object run.json holds beside the status (<see cref="RunFolder.Describe"/>). A session's callback that
/// implements it is described when the run begins, so a callback adds run.json content with no core edit.
/// </summary>
public interface IRunJsonSection
{
    /// <summary>The section's key in run.json: snake_case, one per run folder.</summary>
    string Name { get; }

    /// <summary>The section's properties, written inside its object (the folder writes the braces).</summary>
    void Write(Utf8JsonWriter json);
}
