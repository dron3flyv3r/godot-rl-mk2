using System;
using System.IO;

namespace GodotRL.Tools;

/// <summary>Opening a recording that a game may still be writing.</summary>
internal static class RecordingFile
{
    public static FileStream Open(string path) =>
        new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, bufferSize: 1 << 16, FileOptions.SequentialScan);

    /// <summary>What the file system throws for a file that is gone, locked or shorter than it was a moment ago.</summary>
    public static bool IsUnreadable(Exception e) => e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException;
}
