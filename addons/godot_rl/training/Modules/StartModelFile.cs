using GodotRL.Diagnostics;
using GodotRL.Models;
using GodotRL.Models.Starting;

namespace GodotRL;

/// <summary>
/// The model file a module's behaviors begin with (<see cref="RunSetup.Start"/>). It is read when a session needs it, so a
/// resumed run, which goes on from its checkpoint, does not miss a file that is gone.
/// </summary>
/// <param name="Path">The file; empty when the module has none.</param>
/// <param name="Module">The module's name, for messages.</param>
public sealed record StartModelFile(string Path, string Module)
{
    public static readonly DiagnosticCode NoModel = new("start_model.no_model", Severity.Error,
        "An RLStartFromModel node has no model, or one that is not a file of its own.",
        "Set Model on the RLStartFromModel node to an .rlmodel file, or remove the node to train from nothing.");

    /// <summary>The first updates, which train only the value estimate; null: as many as the algorithm needs.</summary>
    public int? WarmUpUpdates { get; init; }
    /// <summary>Makes the policy less sure of its actions at the start.</summary>
    public bool ExploreAgain { get; init; }

    internal StartModel? Read(DiagnosticList diagnostics)
    {
        if (Path.Length == 0)
        {
            diagnostics.Error(NoModel, Module, $"{Module} has no model file to start from.");
            return null;
        }
        return ModelFile.Read(Path, diagnostics) is { } model
            ? new StartModel(model, System.IO.Path.GetFileName(Path)) { WarmUpUpdates = WarmUpUpdates, ExploreAgain = ExploreAgain }
            : null;
    }
}
