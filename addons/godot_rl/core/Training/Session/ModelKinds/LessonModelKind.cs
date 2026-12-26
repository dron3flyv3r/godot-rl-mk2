using System;
using System.Globalization;

namespace GodotRL.Training.Session;

/// <summary>A kind the run keeps once per curriculum lesson, in files named <c>&lt;prefix&gt;&lt;lesson&gt;&lt;suffix&gt;.rlmodel</c>.</summary>
public abstract class LessonModelKind : RunModelKind
{
    protected abstract string Prefix { get; }
    protected virtual string Suffix => "";

    /// <summary><paramref name="number"/> counts from 1, as the Inspector counts lessons.</summary>
    protected abstract string LabelOf(int number);

    public sealed override (string Label, int Place)? Describe(string fileName)
    {
        string end = Suffix + RunFolder.ModelExtension;
        if (fileName.Length <= Prefix.Length + end.Length || !fileName.StartsWith(Prefix, StringComparison.Ordinal) || !fileName.EndsWith(end, StringComparison.Ordinal))
            return null;
        return int.TryParse(fileName.AsSpan(Prefix.Length, fileName.Length - Prefix.Length - end.Length), NumberStyles.None, CultureInfo.InvariantCulture, out int lesson)
            ? (LabelOf(lesson + 1), lesson) : null;
    }
}

public sealed class BestOfLessonModelKind : LessonModelKind
{
    public override string Id => "best_of_lesson";
    public override string Label => "Best of a lesson";
    public override int Order => 20;
    protected override string Prefix => RunFolder.BestOfStagePrefix;
    protected override string LabelOf(int number) => $"Best of lesson {number}";
}

public sealed class LessonCompleteModelKind : LessonModelKind
{
    public override string Id => "lesson_complete";
    public override string Label => "Lesson completed";
    public override int Order => 30;
    protected override string Prefix => RunFolder.StageCompletePrefix;
    protected override string Suffix => RunFolder.StageCompleteSuffix;
    protected override string LabelOf(int number) => $"Lesson {number} complete";
}
