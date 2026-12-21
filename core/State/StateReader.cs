using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using GodotRL.Diagnostics;
using GodotRL.Tensors;

namespace GodotRL.State;

/// <summary>
/// Reads a state blob. Never throws on content: a missing key records <c>state.missing</c>, a size
/// mismatch <c>state.size_mismatch</c>; the tree that started the read throws once at the end.
/// </summary>
public sealed class StateReader
{
    public static readonly DiagnosticCode Missing = new("state.missing", Severity.Error,
        "A checkpoint lacks a value the run needs (a warning when the value is optional and starts fresh).",
        "Resume a checkpoint from the same setup, or start a new run.");
    public static readonly DiagnosticCode SizeMismatch = new("state.size_mismatch", Severity.Error,
        "A checkpoint value has another size or type than the run expects.",
        "Resume with the setup the checkpoint was made with, or start a new run.");
    public static readonly DiagnosticCode Unknown = new("state.unknown", Severity.Warning,
        "A checkpoint holds a value nothing read.",
        "Nothing to fix if you removed a part of training since the checkpoint was saved.");
    public static readonly DiagnosticCode BadName = new("state.bad_name", Severity.Error,
        "A saved-state name is not lowercase snake_case segments.",
        "This points at a bug in GodotRL or in an extension, not in your game: report it with the full message.");

    readonly Blob _blob;
    readonly string _prefix;

    StateReader(Blob blob, string prefix)
    {
        _blob = blob;
        _prefix = prefix;
    }

    public static StateReader FromBytes(ReadOnlyMemory<byte> blob, DiagnosticList diagnostics) => new(Blob.Parse(blob, diagnostics, null), "");

    /// <summary>A blob whose saved keys are read under today's names (<paramref name="keys"/>: saved key to today's).</summary>
    public static StateReader FromBytes(ReadOnlyMemory<byte> blob, DiagnosticList diagnostics, Func<string, string>? keys) =>
        new(Blob.Parse(blob, diagnostics, keys), "");

    public DiagnosticList Diagnostics => _blob.Diagnostics;
    public StateReader Child(string name) => new(_blob, _prefix + name + "/");
    public bool Has(string key) => _blob.Blocks.ContainsKey(_prefix + key);

    public ReadOnlySpan<float> Floats(string key) => MemoryMarshal.Cast<byte, float>(Block(key, BlockType.F32));

    public void Floats(string key, Span<float> into)
    {
        var values = Floats(key);
        if (values.IsEmpty && !Has(key)) return;
        if (values.Length != into.Length)
        {
            Diagnostics.Error(SizeMismatch, _prefix + key, $"{values.Length} values are saved, {into.Length} are expected.");
            return;
        }
        values.CopyTo(into);
    }

    public ReadOnlySpan<double> Doubles(string key) => MemoryMarshal.Cast<byte, double>(Block(key, BlockType.F64));
    public ReadOnlySpan<int> Ints(string key) => MemoryMarshal.Cast<byte, int>(Block(key, BlockType.I32));
    public ReadOnlySpan<byte> Bytes(string key) => Block(key, BlockType.U8);

    /// <summary>Size checked, written to the tensor's device storage.</summary>
    public void Tensor(string key, Tensor into)
    {
        var values = Floats(key);
        if (values.IsEmpty && !Has(key)) return;
        if (values.Length != into.Size)
        {
            Diagnostics.Error(SizeMismatch, _prefix + key, $"{values.Length} values are saved, the tensor holds {into.Size}.");
            return;
        }
        into.Write(values);
    }

    public long Long(string key)
    {
        var values = MemoryMarshal.Cast<byte, long>(Block(key, BlockType.I64));
        return values.Length == 1 ? values[0] : 0;
    }

    public double Double(string key)
    {
        var values = Doubles(key);
        return values.Length == 1 ? values[0] : 0;
    }

    public string Text(string key) => Encoding.UTF8.GetString(Block(key, BlockType.Text));

    /// <summary>True when some saved key lies under <paramref name="name"/>.</summary>
    internal bool HasChild(string name)
    {
        string scope = _prefix + name + "/";
        foreach (var path in _blob.Blocks.Keys)
            if (path.StartsWith(scope, StringComparison.Ordinal)) return true;
        return false;
    }

    internal string PathOf(string name) => _prefix + name;

    /// <summary>The read nesting shared by every reader of this blob: the outermost tree throws at the end.</summary>
    internal ref int Depth => ref _blob.Depth;

    /// <summary>A <c>state.unknown</c> warning for every saved key nothing read.</summary>
    internal void ReportUnread()
    {
        foreach (var (path, block) in _blob.Blocks)
            if (!block.Read) Diagnostics.Warn(Unknown, path, "This saved value was not read by anything.");
    }

    ReadOnlySpan<byte> Block(string key, BlockType type)
    {
        string path = _prefix + key;
        if (!_blob.Blocks.TryGetValue(path, out var block))
        {
            Diagnostics.Error(Missing, path, "Not in the saved state.");
            return default;
        }
        block.Read = true;
        if (block.Type != type)
        {
            Diagnostics.Error(SizeMismatch, path, $"Saved as {StateBlob.Name(block.Type)}, read as {StateBlob.Name(type)}.");
            return default;
        }
        return _blob.Data.Span.Slice(block.Offset, block.Length);
    }

    sealed class BlockInfo(BlockType type, int offset, int length)
    {
        public BlockType Type { get; } = type;
        public int Offset { get; } = offset;
        public int Length { get; } = length;
        public bool Read { get; set; }
    }

    sealed class Blob(ReadOnlyMemory<byte> data, Dictionary<string, BlockInfo> blocks, DiagnosticList diagnostics)
    {
        public int Depth;
        public ReadOnlyMemory<byte> Data { get; } = data;
        public Dictionary<string, BlockInfo> Blocks { get; } = blocks;
        public DiagnosticList Diagnostics { get; } = diagnostics;

        public static Blob Parse(ReadOnlyMemory<byte> data, DiagnosticList diagnostics, Func<string, string>? keys)
        {
            StateBlob.RequireLittleEndian();
            var blocks = new Dictionary<string, BlockInfo>(StringComparer.Ordinal);
            var span = data.Span;
            if (span.Length < 4) return Broken(data, blocks, diagnostics, "The state blob is shorter than its header length.");
            int headerLength = (int)System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(span);
            if (headerLength < 0 || 4 + headerLength > span.Length) return Broken(data, blocks, diagnostics, "The state header runs past the end.");
            int payloadStart = 4 + headerLength, at = 0;
            try
            {
                using var json = JsonDocument.Parse(data.Slice(4, headerLength));
                foreach (var entry in json.RootElement.GetProperty("blocks").EnumerateArray())
                {
                    string path = entry.GetProperty("path").GetString() ?? "";
                    if (!StateBlob.TryParse(entry.GetProperty("type").GetString() ?? "", out var type))
                        return Broken(data, blocks, diagnostics, $"'{path}' has an unknown block type.");
                    int length = checked(entry.GetProperty("count").GetInt32() * StateBlob.ElementSize(type));
                    at = (at + StateBlob.Alignment - 1) / StateBlob.Alignment * StateBlob.Alignment;
                    if (payloadStart + at + length > span.Length) return Broken(data, blocks, diagnostics, $"'{path}' runs past the end.");
                    blocks[keys?.Invoke(path) ?? path] = new BlockInfo(type, payloadStart + at, length);
                    at += length;
                }
            }
            catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or OverflowException)
            {
                return Broken(data, blocks, diagnostics, "The state header is not readable: " + e.Message);
            }
            return new Blob(data, blocks, diagnostics);
        }

        static Blob Broken(ReadOnlyMemory<byte> data, Dictionary<string, BlockInfo> blocks, DiagnosticList diagnostics, string message)
        {
            diagnostics.Error(SizeMismatch, "", message);
            return new Blob(data, blocks, diagnostics);
        }
    }
}
