using System.Text.Json;

namespace GodotRL.Training.Session;

/// <summary>
/// One named part of what a session reports about its run: written into run.json beside the status and into the
/// session's live status (the editor reads both with the same section reader). A session's callback that implements it
/// is described when the session is made, so a callback adds run content with no core edit.
/// </summary>
public interface IRunSection
{
    RunSectionKey Key { get; }

    /// <summary>The section's properties, written inside its object (the caller writes the braces).</summary>
    void Write(Utf8JsonWriter json);
}
