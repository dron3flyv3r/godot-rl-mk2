using GodotRL.Keys;

namespace GodotRL.Training.Session;

/// <summary>
/// Typed name of a run section (<c>progress</c>, <c>lab.notes</c>): its object's key in run.json and in a session's live
/// status. Declared once beside the section; an outside section carries a dotted owner.
/// </summary>
public sealed class RunSectionKey : Key
{
    public RunSectionKey(string name, string? label = null) : base(name, label, KeyNameRules.Code) { }
}
