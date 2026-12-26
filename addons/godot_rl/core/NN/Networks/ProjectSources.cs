using System;
using System.IO;
using System.Linq;

namespace GodotRL.NN.Networks;

/// <summary>
/// The source files of one project folder. An addon may be a link in <c>addons/</c> to a folder elsewhere (a submodule);
/// the compiler then names its files by the folder they really are in, and <see cref="Linked"/> turns that back into the
/// path the project knows.
/// </summary>
public sealed class ProjectSources
{
    const string AddonsFolder = "addons";
    readonly string _root;
    readonly (string Target, string Link)[] _linkedAddons;

    public ProjectSources(string folder)
    {
        ArgumentException.ThrowIfNullOrEmpty(folder);
        _root = AsFolder(folder);
        var addons = new DirectoryInfo(Path.Combine(folder, AddonsFolder));
        _linkedAddons = addons.Exists
            ? addons.EnumerateDirectories().Where(addon => addon.LinkTarget is not null)
                .Select(addon => (AsFolder(addon.ResolveLinkTarget(returnFinalTarget: true)!.FullName), AsFolder(addon.FullName))).ToArray()
            : [];
    }

    /// <summary>The sources in <paramref name="folder"/>; null for no folder, as in an exported game.</summary>
    public static ProjectSources? In(string folder) => string.IsNullOrEmpty(folder) ? null : new ProjectSources(folder);

    /// <summary><paramref name="file"/> with '/' separators, below the link of its addon when that is linked.</summary>
    public string Linked(string file)
    {
        string normalized = Normalized(file);
        foreach (var (target, link) in _linkedAddons)
            if (normalized.StartsWith(target, StringComparison.Ordinal)) return link + normalized[target.Length..];
        return normalized;
    }

    /// <summary>The path of <paramref name="file"/> from the project's folder; null for a file outside it.</summary>
    public string? PathOf(string file)
    {
        string linked = Linked(file);
        return linked.StartsWith(_root, StringComparison.Ordinal) ? linked[_root.Length..] : null;
    }

    internal static string Normalized(string path) => path.Replace('\\', '/');

    internal static string AsFolder(string path) => Normalized(Path.GetFullPath(path)).TrimEnd('/') + "/";
}
