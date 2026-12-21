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

    static string? _project;

    /// <summary>Files below <paramref name="folder"/> are named <c>res://</c> and their path from it.</summary>
    public static void UseProject(string folder)
    {
        ArgumentException.ThrowIfNullOrEmpty(folder);
        _project = Normalized(Path.GetFullPath(folder)).TrimEnd('/') + "/";
    }

    /// <summary>The name of the source file a <c>[CallerFilePath]</c> gave.</summary>
    public static string Of(string file)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (file.StartsWith(ProjectPrefix, StringComparison.Ordinal)) return file;
        string normalized = Normalized(file);
        return _project is { } project && normalized.StartsWith(project, StringComparison.Ordinal)
            ? ProjectPrefix + normalized[project.Length..]
            : Path.GetFileName(normalized);
    }

    static string Normalized(string path) => path.Replace('\\', '/');
}
