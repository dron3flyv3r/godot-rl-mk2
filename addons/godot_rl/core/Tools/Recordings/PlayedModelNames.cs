using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using GodotRL.Training.Session;

namespace GodotRL.Tools;

/// <summary>
/// What the models that played are called: the run and which of its models it is ("12-21 20:46, latest model"), as every run's best model has the
/// same file name. A model under a name of its own is called by that.
/// </summary>
internal static class PlayedModelNames
{
    const string NoModel = "No model", RunNameFormat = "yyyyMMdd_HHmmss";

    /// <summary>How the time in a run's name is written, from the shortest. The last is the whole name.</summary>
    static readonly string?[] TimeFormats = ["MM-dd HH:mm", "MM-dd HH:mm:ss", null];

    /// <summary>One for each, as short as it can be while it tells apart as many as a longer one would. The same model file saved twice cannot be told apart by any.</summary>
    public static IReadOnlyList<string> Of(IReadOnlyList<RecordingSource?> played)
    {
        var choices = TimeFormats.Select(format => played.Select(source => NameOf(source, format)).ToArray());
        return choices.MaxBy(names => names.Distinct().Count())!;
    }

    static string NameOf(RecordingSource? source, string? format)
    {
        if (source is null) return NoModel;
        if (source.Run.Length == 0 || RunModels.KindOf(source.ModelFile) is not { } kind) return source.ModelFile;
        return $"{RunOf(source.Run, format)}, {char.ToLowerInvariant(kind[0])}{kind[1..]}";
    }

    /// <summary>A run is named after the time it started unless the user names it.</summary>
    static string RunOf(string run, string? format) =>
        format is not null && DateTime.TryParseExact(run, RunNameFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var started)
            ? started.ToString(format, CultureInfo.InvariantCulture) : run;
}
