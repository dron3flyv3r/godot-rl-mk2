using Godot;
using GodotRL.Data;
using GodotRL.Training;

namespace GodotRL;

/// <summary>
/// A child of <c>RLAcademy</c> that adds to training through public core objects: a callback, a step transform,
/// and session components set up per run (a curriculum driver, a ranking, a parameter provider). The curriculum
/// node (<c>RLCurriculumLearning</c>) is the first module outside the core.
/// </summary>
[GlobalClass]
public abstract partial class RLAcademyModule : Node
{
    /// <summary>The behaviors this module applies to; empty = all.</summary>
    [Export] public Godot.Collections.Array<Resource> Behaviors { get; set; } = new();

    /// <summary>
    /// Once per run before any session exists (in the Academy's enter-tree notification, so before any node's
    /// <c>_ready</c>), and once more with a fresh setup after preflight: reseed from <see cref="RunSetup.Seeds"/> there.
    /// </summary>
    protected internal virtual void ConfigureRun(RunSetup setup) { }
    /// <summary>Once per session, and once more for preflight.</summary>
    protected internal virtual TrainingCallback? CreateCallback() => null;
    protected internal virtual StepTransform? CreateTransform() => null;
}
