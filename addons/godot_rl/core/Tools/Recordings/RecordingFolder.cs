using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace GodotRL.Tools;

/// <summary>Where recordings are: <c>&lt;runs folder&gt;/_recordings/</c>, beside the runs.</summary>
internal static class RecordingFolder
{
    const string Name = "_recordings";

    /// <summary>Null when the subject does not say where the runs are.</summary>
    public static string? Of(ToolSubject subject) => RunsFolderOf(subject) is { } runs ? Path.Combine(runs, Name) : null;

    /// <summary>A run is <c>&lt;runs&gt;/&lt;run&gt;/&lt;behavior&gt;</c>.</summary>
    static string? RunsFolderOf(ToolSubject subject) =>
        subject.RunsFolder ?? (SubjectRuns.Of(subject).FirstOrDefault() is { } run ? Path.GetDirectoryName(Path.GetDirectoryName(Path.GetFullPath(run))) : null);

    public static IReadOnlyList<(string Path, RecordingSummary Summary)> ListIn(string? folder)
    {
        if (!Directory.Exists(folder)) return [];
        try
        {
            return [.. Directory.EnumerateFiles(folder, "*" + Recording.Extension)
                .Select(path => (Path: path, Summary: RecordingSummary.Of(path)!, Time: File.GetLastWriteTimeUtc(path)))
                .Where(file => file.Summary is { Steps: > 0 })
                .OrderByDescending(file => file.Time).ThenByDescending(file => file.Path, StringComparer.Ordinal)
                .Select(file => (file.Path, file.Summary))];
        }
        catch (Exception e) when (RecordingFile.IsUnreadable(e)) { return []; }
    }
}
