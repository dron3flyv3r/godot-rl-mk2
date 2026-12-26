using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using GodotRL.Diagnostics;
using GodotRL.State;

namespace GodotRL.Tools;

/// <summary>What one tool keeps between openings, per run or model: one JSON file for each type of value.</summary>
public sealed class ToolStorage
{
    public static readonly DiagnosticCode Unreadable = new("tool.storage_unreadable", Severity.Warning,
        "What a tool saved earlier cannot be read, so the tool starts without it.",
        "Nothing to do: the tool writes the file again when it saves. The file may be damaged, or saved by another version of the tool.");
    public static readonly DiagnosticCode NotSaved = new("tool.storage_not_saved", Severity.Error,
        "A tool could not save what it keeps for this run or model.",
        "Check that the disk is not full and that the runs folder can be written to.");

    readonly string _folder;
    readonly DiagnosticList _diagnostics;

    internal ToolStorage(string folder, DiagnosticList diagnostics)
    {
        _folder = folder;
        _diagnostics = diagnostics;
    }

    /// <summary>The last saved value of this type; null when there is none or it cannot be read (then a warning says so).</summary>
    public T? Load<T>() where T : class
    {
        string path = PathOf(typeof(T));
        if (!File.Exists(path)) return null;
        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllBytes(path), StorageJson.Options);
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            _diagnostics.Warn(Unreadable, path, e.Message);
            return null;
        }
    }

    /// <summary>Replaces the saved value of this type. Only an action may save: <c>Run</c> has no side effects.</summary>
    public void Save<T>(T value) where T : class
    {
        ArgumentNullException.ThrowIfNull(value);
        string path = PathOf(typeof(T));
        byte[] json = JsonSerializer.SerializeToUtf8Bytes(value, StorageJson.Options);
        try
        {
            Directory.CreateDirectory(_folder);
            AtomicFile.Write(path, stream => stream.Write(json));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _diagnostics.Error(NotSaved, path, e.Message);
            throw DiagnosticException.Of(NotSaved, path, e.Message);
        }
    }

    /// <summary>Named by the type's full name, type arguments included.</summary>
    string PathOf(Type type) =>
        Path.Combine(_folder, string.Concat(type.ToString().Select(c => char.IsLetterOrDigit(c) || c is '.' or '_' ? c : '_')) + ".json");
}
