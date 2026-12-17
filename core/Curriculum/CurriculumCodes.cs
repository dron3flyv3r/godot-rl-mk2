using GodotRL.Diagnostics;

namespace GodotRL.Curriculum;

/// <summary>The curriculum checks' diagnostic codes.</summary>
public static class CurriculumCodes
{
    /// <summary>A lesson sets a field the parameter class does not have.</summary>
    public static readonly DiagnosticCode UnknownField = new("curriculum.unknown_field", Severity.Error,
        "A lesson sets a parameter the parameter script does not have.",
        "Remove the value from the lesson, or add the field to the parameter script.");
    /// <summary>A value does not fit its field (size, range, choices) or its kind's rules.</summary>
    public static readonly DiagnosticCode BadValue = new("curriculum.bad_value", Severity.Error,
        "A lesson's value does not fit its parameter (size, range or choices), or the curriculum resource is missing.",
        "Fix the value in the lesson, or set the curriculum node's curriculum to an RLCurriculum resource.");
    /// <summary>A value names a distribution kind the catalog does not have.</summary>
    public static readonly DiagnosticCode UnknownKind = new("curriculum.unknown_kind", Severity.Error,
        "A lesson value names a kind of value (fixed, range, choice, ramp…) that does not exist.",
        "Pick the value's kind again in the lesson.");
    /// <summary>A field has no value in a lesson and no declared value to fall back on.</summary>
    public static readonly DiagnosticCode UnsetField = new("curriculum.unset_field", Severity.Error,
        "A parameter has no value in the first lesson and no default to fall back on.",
        "Set the parameter in the curriculum's base values or in the first lesson.");
    /// <summary>A lesson other than the last has no goal.</summary>
    public static readonly DiagnosticCode MissingGoal = new("curriculum.missing_goal", Severity.Error,
        "A lesson other than the last has no goal, so training could never move past it.",
        "Give every lesson but the last a goal.");
    /// <summary>A goal's window, threshold, minimum steps or metric cannot be used.</summary>
    public static readonly DiagnosticCode BadGoal = new("curriculum.bad_goal", Severity.Error,
        "A lesson's goal cannot be used: its window is below 1, its minimum steps negative, its threshold not a number, or it measures a metric it does not name.",
        "Fix the goal of that lesson in the curriculum resource.");
    /// <summary>The revisit share is outside 0 … 0.5.</summary>
    public static readonly DiagnosticCode BadRevisitShare = new("curriculum.bad_revisit_share", Severity.Error,
        "The curriculum's revisit share is outside 0 to 0.5.",
        "Set the curriculum's Revisit Share between 0 and 0.5.");
    /// <summary>A resumed state does not fit the curriculum (lessons or goal changed); training goes on from a safe point.</summary>
    public static readonly DiagnosticCode ResumeChanged = new("curriculum.resume_changed", Severity.Warning,
        "The run was resumed, but its curriculum changed since it was saved; training goes on from a safe point.",
        "Nothing to fix if you meant to change the curriculum; resume with the old curriculum to continue exactly.");
}
