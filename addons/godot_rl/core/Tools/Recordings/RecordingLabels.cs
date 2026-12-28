using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace GodotRL.Tools;

/// <summary>
/// What recordings are called in a list: what tells them apart, so the scene, the model that played, or both, and the steps; with the time where that names two.
/// </summary>
internal static class RecordingLabels
{
    /// <summary>The second is for two recordings of one minute.</summary>
    static readonly string[] TimeFormats = ["MM-dd HH:mm", "MM-dd HH:mm:ss"];

    public static IReadOnlyList<string> Of(IReadOnlyList<(string Path, RecordingSummary Summary)> files) =>
        Apart([.. NamesOf(files).Zip(files, (name, file) => $"{name} · {StepsOf(file.Summary.Steps)}")], [.. files.Select(TimeOf)]);

    /// <summary>The labels, with the time added to those that are alike.</summary>
    internal static IReadOnlyList<string> Apart(IReadOnlyList<string> plain, IReadOnlyList<DateTime> times)
    {
        var labels = plain;
        foreach (string format in TimeFormats)
        {
            var shared = labels.GroupBy(label => label).Where(group => group.Count() > 1).Select(group => group.Key).ToHashSet();
            if (shared.Count == 0) break;
            labels = [.. labels.Select((label, i) => shared.Contains(label) ? $"{plain[i]} · {times[i].ToString(format, CultureInfo.InvariantCulture)}" : label)];
        }
        return labels;
    }

    static IReadOnlyList<string> NamesOf(IReadOnlyList<(string Path, RecordingSummary Summary)> files)
    {
        string[] scenes = [.. files.Select(file => SceneName(file.Summary.Header.Scene))];
        var played = files.Select(file => file.Summary.Header.Source).ToArray();
        if (played.Distinct().Count() <= 1) return scenes;
        var models = PlayedModelNames.Of(played);
        return scenes.Distinct().Count() <= 1 ? models : [.. models.Zip(scenes, (model, scene) => $"{model} · {scene}")];
    }

    static string StepsOf(int steps) => string.Create(CultureInfo.InvariantCulture, $"{steps:N0} {(steps == 1 ? "step" : "steps")}");

    static string SceneName(string scene) => scene.Length == 0 ? "Recording" : scene[(scene.LastIndexOf('/') + 1)..];

    static DateTime TimeOf((string Path, RecordingSummary Summary) file) => file.Summary.Header.Created ?? File.GetLastWriteTime(file.Path);
}
