using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace GodotRL.Tools;

/// <summary>What is in a folder a tool wrote, measured against the manifest it left there.</summary>
static class OwnedFolder
{
    static readonly EnumerationOptions Everything = new() { RecurseSubdirectories = true, AttributesToSkip = 0, IgnoreInaccessible = false };

    /// <summary>A file or folder the manifest does not account for; null when there is none.</summary>
    public static string? ForeignIn(string folder, FileManifest? manifest) =>
        FilesIn(folder).FirstOrDefault(file => manifest?.OwnerOf(file) is null)
        ?? FoldersIn(folder).FirstOrDefault(inner => manifest?.Needs(inner) is not true);

    public static IEnumerable<string> FilesIn(string folder) =>
        Directory.EnumerateFiles(folder, "*", Everything).Select(path => NameIn(folder, path)).Where(name => name != FileManifest.FileName);

    static IEnumerable<string> FoldersIn(string folder) => Directory.EnumerateDirectories(folder, "*", Everything).Select(path => NameIn(folder, path));

    static string NameIn(string folder, string path) => Path.GetRelativePath(folder, path).Replace('\\', '/');
}
