using System;
using System.IO;
using System.Text;
using GodotRL.Diagnostics;
using GodotRL.Models;

namespace GodotRL.State;

/// <summary>An open <see cref="CheckpointFile"/>: whose policy it is, and its state while the file stays open.</summary>
internal sealed class CheckpointContents
{
    readonly BlockIndex _index;
    readonly StreamSource _blocks;

    CheckpointContents(PolicySignature signature, BlockIndex index, StreamSource blocks)
    {
        Signature = signature;
        _index = index;
        _blocks = blocks;
    }

    public PolicySignature Signature { get; }

    public StateReader State(DiagnosticList diagnostics, Func<string, string>? keys = null) => new(new SavedBlocks(_index, _blocks, diagnostics, keys));

    /// <summary>Null when it is no readable checkpoint; <paramref name="diagnostics"/> then says why.</summary>
    public static CheckpointContents? Open(Stream stream, string path, DiagnosticList diagnostics)
    {
        try
        {
            return Parse(stream, diagnostics);
        }
        catch (EndOfStreamException)
        {
            diagnostics.Error(CheckpointFile.Format, path, "The file is truncated.");
        }
        catch (InvalidDataException e)
        {
            diagnostics.Error(CheckpointFile.Format, path, e.Message);
        }
        return null;
    }

    static CheckpointContents? Parse(Stream stream, DiagnosticList diagnostics)
    {
        using var parts = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
        if (stream.Length < CheckpointFile.Magic.Length || !parts.ReadBytes(CheckpointFile.Magic.Length).AsSpan().SequenceEqual(CheckpointFile.Magic))
            throw new InvalidDataException("Not a GodotRL checkpoint.");
        ushort version = parts.ReadUInt16();
        if (version > CheckpointFile.FormatVersion)
            throw new InvalidDataException($"Checkpoint format {version} is newer than this plugin reads ({CheckpointFile.FormatVersion}).");
        if (version < CheckpointFile.OldestVersion)
            throw new InvalidDataException($"Checkpoint format {version} is older than this plugin reads ({CheckpointFile.OldestVersion}).");
        byte[] signatureJson = Section(parts, parts.ReadUInt32());
        Section(parts, parts.ReadUInt16());
        var (index, first) = version == 2 ? IndexInFront(parts) : IndexAtEnd(parts);
        return SignatureBytes.TryRead(signatureJson, diagnostics, out var signature) ? new(signature, index, new StreamSource(stream, first)) : null;
    }

    static (BlockIndex Index, long First) IndexAtEnd(BinaryReader parts)
    {
        var stream = parts.BaseStream;
        long first = stream.Position, lengthAt = stream.Length - sizeof(uint);
        if (lengthAt < first) throw new EndOfStreamException();
        stream.Position = lengthAt;
        long indexAt = lengthAt - parts.ReadUInt32();
        if (indexAt < first) throw new EndOfStreamException();
        stream.Position = indexAt;
        var index = Index(Section(parts, lengthAt - indexAt));
        return first + index.Size == indexAt ? (index, first) : throw new EndOfStreamException();
    }

    /// <summary>Format 2: u32 length of all that follows, u32 length of the index, the index, the values.</summary>
    static (BlockIndex Index, long First) IndexInFront(BinaryReader parts)
    {
        var stream = parts.BaseStream;
        if (parts.ReadUInt32() > stream.Length - stream.Position) throw new EndOfStreamException();
        var index = Index(Section(parts, parts.ReadUInt32()));
        return index.Size <= stream.Length - stream.Position ? (index, stream.Position) : throw new EndOfStreamException();
    }

    static BlockIndex Index(byte[] json) => BlockIndex.TryParse(json, out var index, out string problem) ? index : throw new InvalidDataException(problem);

    static byte[] Section(BinaryReader parts, long length)
    {
        if (length > parts.BaseStream.Length - parts.BaseStream.Position || length > Array.MaxLength) throw new EndOfStreamException();
        return parts.ReadBytes((int)length);
    }
}
