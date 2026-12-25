using System;
using System.Buffers.Binary;
using System.IO;
using System.Text;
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
    public static readonly DiagnosticCode Format = new("checkpoint.format", Severity.Error,
        "A checkpoint file cannot be read (it is damaged, or from another version).",
        "Resume from another checkpoint of the run, or start a new run.");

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
        try
        {
            WriteParts(temporary, signatureJson, framework, blob);
            File.Move(temporary, path, overwrite: true);
        }
        catch
        {
            File.Delete(temporary);
            throw;
        }
    }

    static void WriteParts(string path, byte[] signatureJson, byte[] framework, byte[] blob)
    {
        using var stream = new FileStream(path, FileMode.Create, FileAccess.Write);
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

    /// <summary>
    /// Checks the signature before any weight loads, then loads <paramref name="root"/>. A <paramref name="migration"/>
    /// first says what a checkpoint saved before a rename counts as, and under which keys its state loads.
    /// </summary>
    public static DiagnosticList Read(string path, IStateful root, PolicySignature expected, IStateMigration? migration = null)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(expected);
        var diagnostics = new DiagnosticList();
        if (!TryOpen(path, diagnostics, out var saved, out var blob)) return diagnostics;
        Func<string, string>? keys = null;
        if (migration?.Migrate(saved, expected, StateReader.FromBytes(blob, new DiagnosticList()), diagnostics) is { } migrated)
        {
            saved = migrated.Signature;
            keys = migrated.Keys;
        }
        if (diagnostics.HasErrors) return diagnostics;
        expected.Check(saved, diagnostics);
        if (diagnostics.HasErrors) return diagnostics;
        try
        {
            root.Load(StateReader.FromBytes(blob, diagnostics, keys));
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
