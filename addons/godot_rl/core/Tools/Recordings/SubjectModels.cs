using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GodotRL.Diagnostics;
using GodotRL.Models;
using GodotRL.Training.Session;

namespace GodotRL.Tools;

/// <summary>What the models of a page read and give, without building them. All models of one run are alike in this, so one of each stands for the run.</summary>
internal static class SubjectModels
{
    static readonly ConcurrentDictionary<string, (string Stamp, ModelHeader Header)> Known = new(StringComparer.Ordinal);

    public static IReadOnlyList<ModelHeader> Of(ToolSubject subject) => [.. Paths(subject).Select(HeaderOf).OfType<ModelHeader>()];

    static IEnumerable<string> Paths(ToolSubject subject)
    {
        if (subject.ModelPath is { } model && File.Exists(model)) yield return model;
        foreach (string run in subject.ShownRuns.Prepend(subject.RunFolder).OfType<string>().Distinct())
            if (RunModels.In(run).FirstOrDefault() is { } first) yield return Path.Combine(run, first.FileName);
    }

    /// <summary>Null when the file cannot be read.</summary>
    public static ModelHeader? HeaderOf(string path)
    {
        string stamp = FileStamp.Of(path);
        if (Known.TryGetValue(path, out var known) && known.Stamp == stamp) return known.Header;
        if (ModelFile.Read(path, new DiagnosticList())?.Header is not { } header) return null;
        Known[path] = (stamp, header);
        return header;
    }
}
