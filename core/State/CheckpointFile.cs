using System;
using System.Buffers.Binary;
using System.IO;
using System.Text;
using System.Text.Json;
using GodotRL.Diagnostics;
using GodotRL.Models;

namespace GodotRL.State;

/// <summary>
/// The .rlckpt file: <c>"GDRLCKPT"</c>, u16 version, signature JSON, framework version, one state blob.
/// Written to <c>path.tmp</c> and moved, so a crash never corrupts the last good file.
/// Sections are length-prefixed: u32 signature length, u16 framework length, u32 blob length (little-endian).
/// </summary>
public static class CheckpointFile
{
    public const ushort FormatVersion = 2;
    public static readonly DiagnosticCode Format = new("checkpoint.format");

    static ReadOnlySpan<byte> Magic => "GDRLCKPT"u8;

    public static void Write(string path, IStateful root, PolicySignature signature)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(signature);
        var state = new StateWriter();
        root.Save(state);
        byte[] blob = state.ToBytes();
        byte[] signatureJson = SignatureBytes.Of(signature);
        byte[] framework = Encoding.UTF8.GetBytes(FrameworkVersion);

        string temporary = path + ".tmp";
        using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write))
        {
            Span<byte> number = stackalloc byte[4];
            stream.Write(Magic);
            BinaryPrimitives.WriteUInt16LittleEndian(number, FormatVersion);
            stream.Write(number[..2]);
            BinaryPrimitives.WriteUInt32LittleEndian(number, (uint)signatureJson.Length);
            stream.Write(number);
            stream.Write(signatureJson);
            BinaryPrimitives.WriteUInt16LittleEndian(number, (ushort)framework.Length);
            stream.Write(number[..2]);
            stream.Write(framework);
            BinaryPrimitives.WriteUInt32LittleEndian(number, (uint)blob.Length);
            stream.Write(number);
            stream.Write(blob);
        }
        File.Move(temporary, path, overwrite: true);
    }

    /// <summary>Checks the signature before any weight loads, then loads <paramref name="root"/>.</summary>
    public static DiagnosticList Read(string path, IStateful root, PolicySignature expected)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(expected);
        var diagnostics = new DiagnosticList();
        if (!TryOpen(path, diagnostics, out var saved, out var blob)) return diagnostics;
        expected.Check(saved, diagnostics);
        if (diagnostics.HasErrors) return diagnostics;
        try
        {
            root.Load(StateReader.FromBytes(blob, diagnostics));
        }
        catch (DiagnosticException)
        {
            // The reader wrote its problems into the list the caller gets.
        }
        return diagnostics;
    }

    /// <summary>Throws a <see cref="DiagnosticException"/> when the file is not a readable checkpoint.</summary>
    public static PolicySignature ReadSignature(string path)
    {
        var diagnostics = new DiagnosticList();
        return TryOpen(path, diagnostics, out var signature, out _) ? signature : throw new DiagnosticException(diagnostics);
    }

    /// <summary>The core assembly's version, written into every checkpoint for support questions.</summary>
    public static string FrameworkVersion => typeof(CheckpointFile).Assembly.GetName().Version?.ToString() ?? "0";

    static bool TryOpen(string path, DiagnosticList diagnostics, out PolicySignature signature, out ReadOnlyMemory<byte> blob)
    {
        signature = null!;
        blob = default;
        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            diagnostics.Error(Format, path, $"Cannot read the checkpoint: {e.Message}");
            return false;
        }
        var reader = new SectionReader(bytes);
        if (!reader.Bytes(Magic.Length, out var magic) || !magic.Span.SequenceEqual(Magic))
            return Bad(diagnostics, path, "Not a GodotRL checkpoint.");
        if (!reader.UInt16(out ushort version)) return Bad(diagnostics, path, "The file is truncated.");
        if (version > FormatVersion) return Bad(diagnostics, path, $"Checkpoint format {version} is newer than this plugin reads ({FormatVersion}).");
        if (version < FormatVersion) return Bad(diagnostics, path, $"Checkpoint format {version} is older than this plugin reads ({FormatVersion}).");
        if (!reader.UInt32(out uint signatureLength) || !reader.Bytes((int)signatureLength, out var signatureJson)
            || !reader.UInt16(out ushort frameworkLength) || !reader.Bytes(frameworkLength, out _)
            || !reader.UInt32(out uint blobLength) || !reader.Bytes((int)blobLength, out blob))
            return Bad(diagnostics, path, "The file is truncated.");
        if (!SignatureBytes.TryRead(signatureJson, diagnostics, out signature)) return false;
        return true;
    }

    static bool Bad(DiagnosticList diagnostics, string path, string message)
    {
        diagnostics.Error(Format, path, message);
        return false;
    }
}

/// <summary>A signature as UTF-8 JSON, the form checkpoints and snapshots carry.</summary>
internal static class SignatureBytes
{
    public static byte[] Of(PolicySignature signature)
    {
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer)) signature.WriteJson(json);
        return buffer.ToArray();
    }

    public static bool TryRead(ReadOnlyMemory<byte> json, DiagnosticList diagnostics, out PolicySignature signature)
    {
        var found = new DiagnosticList();
        try
        {
            using var document = JsonDocument.Parse(json);
            signature = PolicySignature.ReadJson(document.RootElement, found);
        }
        catch (JsonException e)
        {
            found.Error(CheckpointFile.Format, "signature", $"The signature is not JSON: {e.Message}");
            signature = null!;
        }
        diagnostics.AddRange(found);
        return !found.HasErrors;
    }
}

/// <summary>Little-endian reads over a byte array that report a short read instead of throwing.</summary>
internal struct SectionReader(ReadOnlyMemory<byte> bytes)
{
    int _at;

    public bool Bytes(int count, out ReadOnlyMemory<byte> section)
    {
        if (count < 0 || _at + count > bytes.Length)
        {
            section = default;
            return false;
        }
        section = bytes.Slice(_at, count);
        _at += count;
        return true;
    }

    public bool UInt16(out ushort value)
    {
        bool ok = Bytes(2, out var b);
        value = ok ? BinaryPrimitives.ReadUInt16LittleEndian(b.Span) : (ushort)0;
        return ok;
    }

    public bool UInt32(out uint value)
    {
        bool ok = Bytes(4, out var b);
        value = ok ? BinaryPrimitives.ReadUInt32LittleEndian(b.Span) : 0;
        return ok;
    }

    public bool Int32(out int value)
    {
        bool ok = Bytes(4, out var b);
        value = ok ? BinaryPrimitives.ReadInt32LittleEndian(b.Span) : 0;
        return ok;
    }
}
