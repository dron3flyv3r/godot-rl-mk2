using GodotRL.Diagnostics;

namespace GodotRL.Curriculum;

/// <summary>The curriculum checks' diagnostic codes.</summary>
public static class CurriculumCodes
{
    /// <summary>A lesson sets a field the parameter class does not have.</summary>
    public static readonly DiagnosticCode UnknownField = new("curriculum.unknown_field");
    /// <summary>A value does not fit its field (size, range, choices) or its kind's rules.</summary>
    public static readonly DiagnosticCode BadValue = new("curriculum.bad_value");
    /// <summary>A value names a distribution kind the catalog does not have.</summary>
    public static readonly DiagnosticCode UnknownKind = new("curriculum.unknown_kind");
    /// <summary>A field has no value in a lesson and no declared value to fall back on.</summary>
    public static readonly DiagnosticCode UnsetField = new("curriculum.unset_field");
    /// <summary>A lesson other than the last has no goal.</summary>
    public static readonly DiagnosticCode MissingGoal = new("curriculum.missing_goal");
    /// <summary>A goal's window, threshold, minimum steps or metric cannot be used.</summary>
    public static readonly DiagnosticCode BadGoal = new("curriculum.bad_goal");
    /// <summary>The revisit share is outside 0 … 0.5.</summary>
    public static readonly DiagnosticCode BadRevisitShare = new("curriculum.bad_revisit_share");
    /// <summary>A resumed state does not fit the curriculum (lessons or goal changed); training goes on from a safe point.</summary>
    public static readonly DiagnosticCode ResumeChanged = new("curriculum.resume_changed");
}
