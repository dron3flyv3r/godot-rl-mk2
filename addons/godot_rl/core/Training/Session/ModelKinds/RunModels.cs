using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GodotRL.Discovery;

namespace GodotRL.Training.Session;

/// <summary>A model file a run kept.</summary>
public sealed record RunModel(string FileName, string Label);

public static class RunModels
{
    /// <summary>Every model in the run's folder: the best first, then by kind; a file of no known kind comes last, under its own name.</summary>
    public static IReadOnlyList<RunModel> In(string folder)
    {
        if (!Directory.Exists(folder)) return [];
        return Directory.EnumerateFiles(folder, "*" + RunFolder.ModelExtension)
            .Select(path => Place(Path.GetFileName(path)))
            .OrderBy(m => m.Order).ThenBy(m => m.Place).ThenBy(m => m.Model.FileName, StringComparer.Ordinal)
            .Select(m => m.Model)
            .ToArray();
    }

    /// <summary>What a model of this file name is in any run ("Best model"); null for a name no kind gives.</summary>
    public static string? KindOf(string fileName) => Catalog<RunModelKind>.All.Select(kind => kind.Describe(fileName)?.Label).FirstOrDefault(label => label is not null);

    static (RunModel Model, int Order, int Place) Place(string fileName)
    {
        foreach (var kind in Catalog<RunModelKind>.All)
            if (kind.Describe(fileName) is { } found) return (new RunModel(fileName, found.Label), kind.Order, found.Place);
        return (new RunModel(fileName, Path.GetFileNameWithoutExtension(fileName)), int.MaxValue, 0);
    }
}
