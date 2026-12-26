using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace GodotRL.Tools;

/// <summary>
/// The hidden names one write uses beside its target, all with one id: the staging folder, the folder the old files wait in, and a lock
/// file that is held open for as long as the write lives. The system lets go of it when the process dies, so a place whose lock can be
/// taken is a leftover.
/// </summary>
sealed class SwapPlace : IDisposable
{
    const string StagingEnd = ".unfinished", AsideEnd = ".previous", LockEnd = ".writing";
    static readonly string[] Ends = [StagingEnd, AsideEnd, LockEnd];

    readonly FileStream _lock;

    SwapPlace(string target, string id)
    {
        Id = id;
        string hidden = Path.Combine(Path.GetDirectoryName(target)!, StartOf(target) + id);
        Staging = hidden + StagingEnd;
        Aside = hidden + AsideEnd;
        _lock = new FileStream(hidden + LockEnd, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
    }

    public string Id { get; }
    /// <summary>Holds nothing anyone needs unless the write is alive.</summary>
    public string Staging { get; }
    /// <summary>Holds the target's old files, which may be the only copy.</summary>
    public string Aside { get; }

    /// <summary>A new place; the folder the target is in must be there.</summary>
    public static SwapPlace New(string target) => new(target, Guid.NewGuid().ToString("N"));

    /// <summary>The places beside the target that no living write holds. The caller holds them until it disposes them.</summary>
    public static IReadOnlyList<SwapPlace> TakeLeftovers(string target)
    {
        if (!Directory.Exists(Path.GetDirectoryName(target))) return [];
        return [.. IdsBeside(target).Select(id => TryTake(target, id)).OfType<SwapPlace>()];
    }

    public void Dispose() => _lock.Dispose();

    static SwapPlace? TryTake(string target, string id)
    {
        try { return new SwapPlace(target, id); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    static string[] IdsBeside(string target)
    {
        string start = StartOf(target);
        return [.. Directory.EnumerateFileSystemEntries(Path.GetDirectoryName(target)!).Select(path => IdIn(Path.GetFileName(path), start)).OfType<string>().Distinct()];
    }

    /// <summary>Only a name of exactly this form is one of ours: <c>.exports.0123…ef.previous</c>.</summary>
    static string? IdIn(string name, string start)
    {
        if (!name.StartsWith(start, StringComparison.Ordinal) || Ends.FirstOrDefault(end => name.EndsWith(end, StringComparison.Ordinal)) is not { } end) return null;
        string id = name[start.Length..Math.Max(start.Length, name.Length - end.Length)];
        return Guid.TryParseExact(id, "N", out _) ? id : null;
    }

    static string StartOf(string target) => $".{Path.GetFileName(target)}.";
}
