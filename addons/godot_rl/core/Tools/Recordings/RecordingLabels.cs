using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace GodotRL.Tools;

/// <summary>What recordings are called in a list: the scene and the steps, with the time where that names two.</summary>
internal static class RecordingLabels
{
    /// <summary>The second is for two recordings of one minute.</summary>
    static readonly string[] TimeFormats = ["MM-dd HH:mm", "MM-dd HH:mm:ss"];

    public static IReadOnlyList<string> Of(IReadOnlyList<(string Path, RecordingSummary Summary)> files)
    {
        var plain = files.Select(file => PlainOf(file.Summary)).ToArray();
        var labels = plain;
        foreach (string format in TimeFormats)
        {
            var shared = labels.GroupBy(label => label).Where(group => group.Count() > 1).Select(group => group.Key).ToHashSet();
            if (shared.Count == 0) break;
            labels = [.. labels.Select((label, i) => shared.Contains(label) ? $"{plain[i]} · {TimeOf(files[i]).ToString(format, CultureInfo.InvariantCulture)}" : label)];
        }
        return labels;
    }

    static string PlainOf(RecordingSummary summary) =>
        string.Create(CultureInfo.InvariantCulture, $"{SceneName(summary.Header.Scene)} · {summary.Steps:N0} {(summary.Steps == 1 ? "step" : "steps")}");

    static string SceneName(string scene) => scene.Length == 0 ? "Recording" : scene[(scene.LastIndexOf('/') + 1)..];

    static DateTime TimeOf((string Path, RecordingSummary Summary) file) => file.Summary.Header.Created ?? File.GetLastWriteTime(file.Path);
}
