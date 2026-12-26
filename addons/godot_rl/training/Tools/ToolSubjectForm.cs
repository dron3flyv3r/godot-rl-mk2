using Godot;
using Godot.Collections;

namespace GodotRL.Tools;

/// <summary>The <see cref="ToolSubject"/> in the Dictionary the editor hands over (<see cref="ToolBridge.SubjectKeys"/>).</summary>
static class ToolSubjectForm
{
    public static ToolSubject Read(Dictionary subject) => new(TextOf(subject, ToolBridge.SubjectKeys.RunFolder), TextOf(subject, ToolBridge.SubjectKeys.ModelPath))
    {
        ShownRuns = subject.TryGetValue(ToolBridge.SubjectKeys.ShownRuns, out var runs) ? runs.AsStringArray() : [],
        RunsFolder = TextOf(subject, ToolBridge.SubjectKeys.RunsFolder),
    };

    public static string ProjectFolder(Dictionary subject) => TextOf(subject, ToolBridge.SubjectKeys.ProjectFolder) ?? ProjectSettings.GlobalizePath("res://");

    static string? TextOf(Dictionary subject, string key) => subject.TryGetValue(key, out var value) && value.AsString() is { Length: > 0 } text ? text : null;
}
