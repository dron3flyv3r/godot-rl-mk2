using System.Collections.Generic;
using System.IO;
using System.Linq;
using GodotRL.Diagnostics;
using GodotRL.Training.Session;

namespace GodotRL.Tools;

/// <summary>What runs are called in a list: their names, with the behavior where a name alone names two.</summary>
internal static class RunLabels
{
    public static IReadOnlyList<string> Of(IReadOnlyList<string> folders)
    {
        var runs = folders.Select(folder => (Folder: folder, Record: RunRecord.Read(folder, new DiagnosticList()))).ToArray();
        var shared = runs.GroupBy(r => r.Record?.Name).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
        return runs.Select(r => r.Record is not { } record ? Path.GetFileName(r.Folder)
            : shared.Contains(record.Name) ? $"{record.Name} ({record.Behavior})" : record.Name).ToArray();
    }
}
