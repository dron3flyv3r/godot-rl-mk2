using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using GodotRL.Diagnostics;

namespace GodotRL.Tools;

/// <summary>Writes into a hidden folder beside the target, which takes the target's place in <see cref="Finish"/>.</summary>
sealed class StagedFiles : ToolFiles
{
    static readonly EnumerationOptions Everything = new() { RecurseSubdirectories = true, AttributesToSkip = 0, IgnoreInaccessible = false };

    readonly Lock _gate = new();
    readonly string _target;
    readonly string _staging;
    readonly string _aside;
    readonly string _toolId;
    readonly CancellationToken _cancellation;
    readonly Dictionary<string, WrittenFile> _written = [];
    /// <summary>The folders above the target that were not there before, the deepest first.</summary>
    readonly string[] _newParents;
    bool _closed;

    StagedFiles(string target, string toolId, CancellationToken cancellation)
    {
        _target = target;
        _toolId = toolId;
        _cancellation = cancellation;
        string hidden = Path.Combine(Path.GetDirectoryName(target)!, $".{Path.GetFileName(target)}.{Guid.NewGuid():N}");
        _staging = hidden + ".unfinished";
        _aside = hidden + ".previous";
        _newParents = [.. FoldersAbove(target).TakeWhile(folder => !Directory.Exists(folder))];
    }

    /// <param name="project">Where a relative <paramref name="folder"/> starts.</param>
    public static StagedFiles Open(string folder, string project, string toolId, CancellationToken cancellation) => Writing(folder, () =>
    {
        var files = new StagedFiles(TargetOf(folder, project), toolId, cancellation);
        files.RequireOwnTarget();
        Directory.CreateDirectory(files._staging);
        return files;
    });

    public override void Text(string name, string text, string about = "")
    {
        ArgumentNullException.ThrowIfNull(text);
        Bytes(name, Encoding.UTF8.GetBytes(text), about);
    }

    public override void Bytes(string name, ReadOnlySpan<byte> bytes, string about = "")
    {
        string inside = InsideName(name);
        lock (_gate)
        {
            RequireOpen();
            try
            {
                string path = Path.Combine(_staging, inside);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllBytes(path, bytes);
            }
            catch (Exception e) when (IsFileError(e)) { throw WriteFailed(_target, e); }
            _written[inside] = new WrittenFile(inside, about, bytes.Length);
        }
    }

    public override Files Finish()
    {
        lock (_gate)
        {
            RequireOpen();
            return Writing(_target, () =>
            {
                var manifest = new FileManifest(_toolId, _written.Keys.ToHashSet());
                RequireOwnTarget();
                KeepGodotsFiles(manifest);
                manifest.WriteTo(_staging);
                FolderSwap.Replace(_target, _staging, _aside);
                _closed = true;
                return new Files(_target, _written.Values.ToArray());
            });
        }
    }

    public override void Dispose()
    {
        lock (_gate)
        {
            if (_closed) return;
            _closed = true;
            FolderSwap.DeleteIfPossible(_staging);
            foreach (string parent in _newParents) FolderSwap.DeleteIfEmpty(parent);
        }
    }

    void RequireOpen()
    {
        _cancellation.ThrowIfCancellationRequested();
        ObjectDisposedException.ThrowIf(_closed, this);
    }

    void RequireOwnTarget()
    {
        if (File.Exists(_target)) throw DiagnosticException.Of(ToolFileCodes.BadFolder, _target, $"{_target} is a file, not a folder.");
        if (!Directory.Exists(_target)) return;
        var manifest = FileManifest.ReadFrom(_target) is { } found && found.ToolId == _toolId ? found : null;
        string? foreign = FilesIn(_target).FirstOrDefault(file => manifest?.OwnerOf(file) is null)
            ?? FoldersIn(_target).FirstOrDefault(folder => manifest?.Needs(folder) is not true);
        if (foreign is not null)
            throw DiagnosticException.Of(ToolFileCodes.ForeignFiles, _target, $"{_target} holds {foreign}, which this tool did not write.");
    }

    /// <summary>A file written again keeps its import settings and its uid.</summary>
    void KeepGodotsFiles(FileManifest manifest)
    {
        if (!Directory.Exists(_target)) return;
        foreach (string name in FilesIn(_target))
            if (!manifest.Files.Contains(name) && manifest.OwnerOf(name) is not null)
                File.Copy(Path.Combine(_target, name), Path.Combine(_staging, name));
    }

    static IEnumerable<string> FilesIn(string folder) =>
        Directory.EnumerateFiles(folder, "*", Everything).Select(path => NameIn(folder, path)).Where(name => name != FileManifest.FileName);

    static IEnumerable<string> FoldersIn(string folder) => Directory.EnumerateDirectories(folder, "*", Everything).Select(path => NameIn(folder, path));

    static string NameIn(string folder, string path) => Path.GetRelativePath(folder, path).Replace('\\', '/');

    static IEnumerable<string> FoldersAbove(string path)
    {
        for (string? folder = Path.GetDirectoryName(path); folder is not null; folder = Path.GetDirectoryName(folder)) yield return folder;
    }

    static string TargetOf(string folder, string project)
    {
        if (string.IsNullOrWhiteSpace(folder) || folder.Contains("://"))
            throw DiagnosticException.Of(ToolFileCodes.BadFolder, folder, $"'{folder}' is not a folder on disk.");
        string full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder, project));
        if (Path.GetDirectoryName(full) is null) throw DiagnosticException.Of(ToolFileCodes.BadFolder, folder, $"{full} is the root of a drive.");
        return Directory.Exists(full) ? new DirectoryInfo(full).ResolveLinkTarget(returnFinalTarget: true)?.FullName ?? full : full;
    }

    static string InsideName(string name)
    {
        string inside = (name ?? "").Replace('\\', '/');
        bool isInside = !inside.Contains(':') && inside.Split('/').All(part => part.Trim() is not ("" or "." or ".."));
        if (!isInside || inside == FileManifest.FileName)
            throw DiagnosticException.Of(ToolFileCodes.BadName, name ?? "", $"'{name}' cannot be a file of the output folder.");
        return inside;
    }

    static T Writing<T>(string folder, Func<T> write)
    {
        try { return write(); }
        catch (Exception e) when (IsFileError(e)) { throw WriteFailed(folder, e); }
    }

    static bool IsFileError(Exception e) => e is IOException or UnauthorizedAccessException;

    static DiagnosticException WriteFailed(string folder, Exception e) =>
        DiagnosticException.Of(ToolFileCodes.WriteFailed, folder, $"The files could not be written: {e.Message}");
}
