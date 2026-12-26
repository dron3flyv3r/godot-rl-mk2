using System;
using System.IO;

namespace GodotRL.Tools;

/// <summary>Puts one folder in the place of another, beside which it stands, or leaves both as they were.</summary>
static class FolderSwap
{
    /// <summary>Puts the place's staging folder at <paramref name="target"/>; the old folder waits aside until the new one is in.</summary>
    public static void Replace(string target, SwapPlace place)
    {
        bool replaces = Directory.Exists(target);
        if (replaces) Directory.Move(target, place.Aside);
        try { Directory.Move(place.Staging, target); }
        catch
        {
            if (replaces) Directory.Move(place.Aside, target);
            throw;
        }
        if (replaces) DiscardAside(place);
    }

    /// <summary>
    /// Deletes the old files once they are not needed. They first become the staging folder: a folder that is half deleted must never
    /// pass for a target's old files.
    /// </summary>
    public static void DiscardAside(SwapPlace place)
    {
        try { Directory.Move(place.Aside, place.Staging); }
        catch (Exception e) when (IsFileError(e)) { return; }
        DeleteIfPossible(place.Staging);
    }

    public static void DeleteIfEmpty(string folder)
    {
        try { Directory.Delete(folder); }
        catch (Exception e) when (IsFileError(e)) { }
    }

    public static void DeleteIfPossible(string folder)
    {
        try
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
        catch (Exception e) when (IsFileError(e)) { }
    }

    static bool IsFileError(Exception e) => e is IOException or UnauthorizedAccessException;
}
