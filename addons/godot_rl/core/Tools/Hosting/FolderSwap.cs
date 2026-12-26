using System;
using System.IO;

namespace GodotRL.Tools;

/// <summary>Puts one folder in the place of another, beside which it stands, or leaves both as they were.</summary>
static class FolderSwap
{
    /// <param name="aside">Where the old folder waits until the new one is in place.</param>
    public static void Replace(string target, string with, string aside)
    {
        bool replaces = Directory.Exists(target);
        if (replaces) Directory.Move(target, aside);
        try { Directory.Move(with, target); }
        catch
        {
            if (replaces) Directory.Move(aside, target);
            throw;
        }
        if (replaces) DeleteIfPossible(aside);
    }

    public static void DeleteIfEmpty(string folder)
    {
        try { Directory.Delete(folder); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    public static void DeleteIfPossible(string folder)
    {
        try
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
