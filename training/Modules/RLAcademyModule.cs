using Godot;
using GodotRL.Data;

namespace GodotRL.Training.Modules;

/// <summary>
/// A child of <c>RLAcademy</c> that adds to training: a callback, a step transform. The curriculum node
/// (<c>RLCurriculumLearning</c>) is the first module outside the core.
/// </summary>
[GlobalClass]
public abstract partial class RLAcademyModule : Node
{
    [Export(PropertyHint.TypeString, "24/17:RLBehavior")] public Godot.Collections.Array<Resource> Behaviors { get; set; } = new();

    /// <summary>Once per session, and once more for preflight.</summary>
    protected internal virtual TrainingCallback? CreateCallback() => null;
    protected internal virtual StepTransform? CreateTransform() => null;
}
