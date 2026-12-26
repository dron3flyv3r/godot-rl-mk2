using System;
using System.Runtime.InteropServices;
using System.Text;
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

    readonly SavedBlocks _blocks;
    readonly string _prefix;

    internal StateReader(SavedBlocks blocks) : this(blocks, "") { }

    StateReader(SavedBlocks blocks, string prefix)
    {
        _blocks = blocks;
        _prefix = prefix;
    }

    public static StateReader FromBytes(ReadOnlyMemory<byte> blob, DiagnosticList diagnostics) => FromBytes(blob, diagnostics, null);

    /// <summary>A blob whose saved keys are read under today's names (<paramref name="keys"/>: saved key to today's).</summary>
    public static StateReader FromBytes(ReadOnlyMemory<byte> blob, DiagnosticList diagnostics, Func<string, string>? keys) =>
        new(SavedBlocks.Parse(blob, diagnostics, keys));

    public DiagnosticList Diagnostics => _blocks.Diagnostics;
    public StateReader Child(string name) => new(_blocks, _prefix + name + "/");
    public bool Has(string key) => _blocks.Has(_prefix + key);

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
        foreach (var path in _blocks.Paths)
            if (path.StartsWith(scope, StringComparison.Ordinal)) return true;
        return false;
    }

    internal string PathOf(string name) => _prefix + name;

    /// <summary>The read nesting shared by every reader of this blob: the outermost tree throws at the end.</summary>
    internal ref int Depth => ref _blocks.Depth;

    /// <summary>A <c>state.unknown</c> warning for every saved key nothing read.</summary>
    internal void ReportUnread()
    {
        foreach (string path in _blocks.Unread) Diagnostics.Warn(Unknown, path, "This saved value was not read by anything.");
    }

    ReadOnlySpan<byte> Block(string key, BlockType type) => _blocks.Read(_prefix + key, type);
}
