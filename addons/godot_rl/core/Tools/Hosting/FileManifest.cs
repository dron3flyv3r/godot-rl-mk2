using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace GodotRL.Tools;

/// <summary>
/// The small file a tool leaves in a folder it wrote, naming itself and its files, so the folder may be replaced later. Godot skips
/// it: its name starts with a dot. <c>SwapId</c> names the <see cref="SwapPlace"/> that put the folder there.
/// </summary>
sealed record FileManifest(string ToolId, IReadOnlySet<string> Files, string SwapId)
{
    public const string FileName = ".godotrl_files.json";

    /// <summary>What Godot puts beside a file it knows; it belongs to that file.</summary>
    static readonly string[] GodotSuffixes = [".import", ".uid"];

    /// <summary>Null when there is none that can be read.</summary>
    public static FileManifest? ReadFrom(string folder)
    {
        string path = Path.Combine(folder, FileName);
        if (!File.Exists(path)) return null;
        try
        {
            using var json = JsonDocument.Parse(File.ReadAllBytes(path));
            return json.RootElement.ValueKind == JsonValueKind.Object
                && json.RootElement.TryGetProperty("tool", out var tool) && tool.ValueKind == JsonValueKind.String
                && json.RootElement.TryGetProperty("files", out var files) && files.ValueKind == JsonValueKind.Array
                    ? new(tool.GetString()!, files.EnumerateArray().Where(f => f.ValueKind == JsonValueKind.String).Select(f => f.GetString()!).ToHashSet(),
                        json.RootElement.TryGetProperty("swap", out var swap) && swap.ValueKind == JsonValueKind.String ? swap.GetString()! : "")
                    : null;
        }
        catch (JsonException) { return null; }
    }

    /// <summary>When the tool finished the folder; long ago when it left no manifest.</summary>
    public static DateTime WrittenAt(string folder) => File.GetLastWriteTimeUtc(Path.Combine(folder, FileName));

    public void WriteTo(string folder)
    {
        using var stream = File.Create(Path.Combine(folder, FileName));
        using var json = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });
        json.WriteStartObject();
        json.WriteString("tool", ToolId);
        json.WriteString("swap", SwapId);
        json.WriteStartArray("files");
        foreach (string file in Files) json.WriteStringValue(file);
        json.WriteEndArray();
        json.WriteEndObject();
    }

    /// <summary>Whether <paramref name="folder"/> is there for one of the files, which may be deleted since.</summary>
    public bool Needs(string folder) => Files.Any(file => file.StartsWith(folder + "/", StringComparison.Ordinal));

    /// <summary>The file <paramref name="name"/> belongs to: itself, or the one Godot made it for.</summary>
    public string? OwnerOf(string name) =>
        Files.Contains(name) ? name : GodotSuffixes.Where(suffix => name.EndsWith(suffix, StringComparison.Ordinal)).Select(suffix => name[..^suffix.Length]).FirstOrDefault(Files.Contains);
}
