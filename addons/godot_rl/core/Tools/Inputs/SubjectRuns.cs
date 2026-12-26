using System.Collections.Generic;
using System.IO;
using System.Linq;
using GodotRL.Training.Session;

namespace GodotRL.Tools;

/// <summary>Which runs a subject stands for: its own, the one that keeps its model, or the shown ones.</summary>
internal static class SubjectRuns
{
    public static IReadOnlyList<string> Of(ToolSubject subject)
    {
        if (OwnRunOf(subject) is { } own) return [own];
        return subject.ShownRuns.Where(RunRecord.ExistsIn).ToArray();
    }

    /// <summary>The run a page on a run, or on a model still in its run's folder, is open on.</summary>
    public static string? OwnRunOf(ToolSubject subject)
    {
        string? folder = subject.RunFolder ?? Path.GetDirectoryName(subject.ModelPath);
        return folder is not null && RunRecord.ExistsIn(folder) ? folder : null;
    }
}
