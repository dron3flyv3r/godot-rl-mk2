using System;
using System.IO;
using System.Linq;

namespace GodotRL.Tools;

/// <summary>
/// Cleans up beside a target after a program that ended in the middle of a write. What a living write holds is not touched. Old files
/// are put back when the target is gone, and deleted only when the target is known to be what replaced them; in doubt they stay.
/// </summary>
static class SwapRecovery
{
    public static void Run(string target)
    {
        var left = SwapPlace.TakeLeftovers(target);
        try
        {
            foreach (var place in left) FolderSwap.DeleteIfPossible(place.Staging);
            if (!Directory.Exists(target)) PutBackNewest(target, [.. left.Where(place => Directory.Exists(place.Aside))]);
            else if (left.FirstOrDefault(place => IsReplaced(target, place)) is { } done) FolderSwap.DiscardAside(done);
        }
        finally
        {
            foreach (var place in left) place.Dispose();
        }
    }

    static void PutBackNewest(string target, SwapPlace[] places)
    {
        if (places.MaxBy(place => FileManifest.WrittenAt(place.Aside)) is not { } newest) return;
        try { Directory.Move(newest.Aside, target); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    static bool IsReplaced(string target, SwapPlace place) =>
        Directory.Exists(place.Aside)
        && FileManifest.ReadFrom(target)?.SwapId == place.Id
        && OwnedFolder.ForeignIn(place.Aside, FileManifest.ReadFrom(place.Aside)) is null;
}
