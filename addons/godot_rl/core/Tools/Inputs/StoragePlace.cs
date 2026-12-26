using System;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace GodotRL.Tools;

/// <summary>
/// Where tools keep what they save about a subject. A run: <c>&lt;run&gt;/tools/</c>, so it is copied and deleted with the run.
/// Anything else goes under the runs folder, never into the game project: a model in <c>.tools/&lt;model&gt;_&lt;hash of its path&gt;/</c>, the
/// shown runs together in <c>.tools/shown_runs/</c> (the run list reads no folder that starts with a dot).
/// </summary>
internal static class StoragePlace
{
    const string InRun = "tools", InRunsFolder = ".tools", ShownRuns = "shown_runs";

    /// <summary>Null when the subject has no run and its runs folder is not known.</summary>
    public static string? Of(ToolSubject subject)
    {
        if (SubjectRuns.OwnRunOf(subject) is { } run) return Path.Combine(run, InRun);
        if (subject.RunsFolder is not { } runs) return null;
        return Path.Combine(runs, InRunsFolder, subject.ModelPath is { } model ? NameOf(model) : ShownRuns);
    }

    static string NameOf(string modelPath)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(modelPath)));
        return string.Create(CultureInfo.InvariantCulture, $"{Path.GetFileNameWithoutExtension(modelPath)}_{Convert.ToHexStringLower(hash.AsSpan(0, 6))}");
    }
}
