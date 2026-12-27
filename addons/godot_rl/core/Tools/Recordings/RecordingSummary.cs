using System;
using System.Collections.Concurrent;
using System.IO;
using GodotRL.Diagnostics;

namespace GodotRL.Tools;

/// <summary>
/// What a list says about a recording without loading it: the header, and how many whole steps there are, found by stepping over the records.
/// Kept until the file changes.
/// </summary>
internal sealed record RecordingSummary(RecordingHeader Header, int Steps)
{
    const int ChunkBytes = 1024;

    static readonly ConcurrentDictionary<string, (string Stamp, RecordingSummary? Summary)> Known = new(StringComparer.Ordinal);

    /// <summary>Null when the file is no recording or cannot be read now.</summary>
    public static RecordingSummary? Of(string path)
    {
        string stamp = FileStamp.Of(path);
        if (Known.TryGetValue(path, out var known) && known.Stamp == stamp) return known.Summary;
        RecordingSummary? summary;
        try { summary = Read(path); }
        catch (Exception e) when (RecordingFile.IsUnreadable(e)) { return null; }
        Known[path] = (stamp, summary);
        return summary;
    }

    static RecordingSummary? Read(string path)
    {
        using var stream = RecordingFile.Open(path);
        return RecordingHeader.Read(stream, path, new DiagnosticList()) is { } header ? new RecordingSummary(header, CountSteps(stream, header)) : null;
    }

    static int CountSteps(FileStream stream, RecordingHeader header)
    {
        var frames = new RecordingFrames(header);
        long length = stream.Length, at = header.Length, chunkStart = 0;
        Span<byte> chunk = stackalloc byte[ChunkBytes];
        int inChunk = 0, steps = 0;
        while (at < length)
        {
            if (at >= chunkStart + inChunk)
            {
                chunkStart = at;
                inChunk = RandomAccess.Read(stream.SafeFileHandle, chunk, at);
                if (inChunk == 0) break;
            }
            byte kind = chunk[(int)(at - chunkStart)];
            long size = frames.BytesOf(kind);
            if (size == 0 || size > length - at) break;
            at += size;
            if (kind == RecordingFrames.Step) steps++;
        }
        return steps;
    }
}
