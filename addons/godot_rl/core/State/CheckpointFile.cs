using System;
using System.IO;
using System.Text;
using GodotRL.Diagnostics;
using GodotRL.Models;

namespace GodotRL.State;

/// <summary>
/// The .rlckpt file: <c>"GDRLCKPT"</c>, u16 version, u32 length and signature JSON, u16 length and framework version, the
/// saved values, their JSON index, u32 length of the index (little-endian). Each value goes straight to the file and is read
/// from it when asked for, so the file may be larger than memory's largest array. Format 2 had one blob with its index in front.
/// Written as an <see cref="AtomicFile"/>, so a crash never corrupts the last good file.
/// </summary>
public static class CheckpointFile
{
    public const ushort FormatVersion = 3;
    internal const ushort OldestVersion = 2;
    public static readonly DiagnosticCode Format = new("checkpoint.format", Severity.Error,
        "A checkpoint file cannot be read (it is damaged, or from another version).",
        "Resume from another checkpoint of the run, or start a new run.");

    internal static ReadOnlySpan<byte> Magic => "GDRLCKPT"u8;

    public static void Write(string path, IStateful root, PolicySignature signature, StateContents contents = StateContents.Everything)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(signature);
        AtomicFile.Write(path, stream => Write(stream, root, signature, contents));
    }

    internal static void Write(Stream stream, IStateful root, PolicySignature signature, StateContents contents)
    {
        byte[] signatureJson = SignatureBytes.Of(signature);
        byte[] framework = Encoding.UTF8.GetBytes(FrameworkVersion);
        using var parts = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        parts.Write(Magic);
        parts.Write(FormatVersion);
        parts.Write((uint)signatureJson.Length);
        parts.Write(signatureJson);
        parts.Write((ushort)framework.Length);
        parts.Write(framework);
        parts.Flush();
        var blocks = new StreamBlocks(stream);
        root.Save(new StateWriter(blocks, contents));
        parts.Write((uint)blocks.WriteIndex());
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
        WhenOpen(path, diagnostics, stream => Read(stream, path, root, expected, migration, diagnostics));
        return diagnostics;
    }

    internal static void Read(Stream stream, string path, IStateful root, PolicySignature expected, IStateMigration? migration, DiagnosticList diagnostics)
    {
        if (CheckpointContents.Open(stream, path, diagnostics) is not { } file) return;
        var saved = file.Signature;
        Func<string, string>? keys = null;
        if (migration?.Migrate(saved, expected, file.State(new DiagnosticList()), diagnostics) is { } migrated)
        {
            saved = migrated.Signature;
            keys = migrated.Keys;
        }
        if (diagnostics.HasErrors) return;
        expected.Check(saved, diagnostics);
        if (diagnostics.HasErrors) return;
        try
        {
            root.Load(file.State(diagnostics, keys));
        }
        catch (DiagnosticException)
        {
            // The reader wrote its problems into the list the caller gets.
        }
    }

    /// <summary>Throws a <see cref="DiagnosticException"/> when the file is not a readable checkpoint.</summary>
    public static PolicySignature ReadSignature(string path)
    {
        var diagnostics = new DiagnosticList();
        PolicySignature? signature = null;
        WhenOpen(path, diagnostics, stream => signature = CheckpointContents.Open(stream, path, diagnostics)?.Signature);
        return signature ?? throw new DiagnosticException(diagnostics);
    }

    /// <summary>The core assembly's version, written into every checkpoint for support questions.</summary>
    public static string FrameworkVersion => typeof(CheckpointFile).Assembly.GetName().Version?.ToString() ?? "0";

    static void WhenOpen(string path, DiagnosticList diagnostics, Action<Stream> read)
    {
        try
        {
            using var stream = File.OpenRead(path);
            read(stream);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            diagnostics.Error(Format, path, $"Cannot read the checkpoint: {e.Message}");
        }
    }
}
