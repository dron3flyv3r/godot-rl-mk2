using GodotRL.Diagnostics;
using GodotRL.Models;

namespace GodotRL.State;

/// <summary>
/// Reads a checkpoint saved before something was renamed: given the saved signature and the saved state (read only to
/// look), it says which signature the saved one now counts as and under which keys its state loads. A problem it finds
/// is written to the diagnostics, and the checkpoint is then not loaded.
/// </summary>
public interface IStateMigration
{
    /// <summary>Null loads the saved state as it is.</summary>
    StateMigration? Migrate(PolicySignature saved, PolicySignature expected, StateReader state, DiagnosticList diagnostics);
}
