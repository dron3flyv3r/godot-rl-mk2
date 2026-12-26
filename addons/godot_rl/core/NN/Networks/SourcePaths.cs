using System;
using System.IO;

namespace GodotRL.NN.Networks;

/// <summary>
/// How a C# layer's source file is named in a trace and a model file: as the project names it (<c>res://…</c>), so the
/// editor can open it and no machine's folders are written into a model. The host names the project's folder once
/// (<see cref="UseProject"/>); a file outside it, or before, is named by its file name only.
/// </summary>
public static class SourcePaths
{
    public const string ProjectPrefix = "res://";

    static Lazy<ProjectSources?>? _project;

    /// <summary>
    /// Files below the folder are named <c>res://</c> and their path from it. <paramref name="folder"/> is asked when the
    /// first file is named, not now: the game assembly of an exported game loads before Godot can answer.
    /// </summary>
    public static void UseProject(Func<string> folder) => _project = new(() => ProjectSources.In(folder()));

    /// <summary>The name of the source file a <c>[CallerFilePath]</c> gave.</summary>
    public static string Of(string file)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (file.StartsWith(ProjectPrefix, StringComparison.Ordinal)) return file;
        return _project?.Value?.PathOf(file) is { } path ? ProjectPrefix + path : Path.GetFileName(ProjectSources.Normalized(file));
    }

    /// <summary><paramref name="file"/> as the project reaches it: through the link of a linked addon.</summary>
    internal static string Linked(string file) => _project?.Value?.Linked(file) ?? ProjectSources.Normalized(file);
}
