using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using GodotRL.Actions;
using GodotRL.Diagnostics;
using GodotRL.Discovery;
using GodotRL.NN.Graphs;
using GodotRL.Observations;

namespace GodotRL.Models;

/// <summary>Which settings a model exposes at inference, with defaults and limits.</summary>
public sealed record ModelSetting(string Name, float Default, float Min, float Max)
{
    public static ModelSetting Of(Keys.Setting setting) =>
        new((setting ?? throw new ArgumentNullException(nameof(setting))).Name, setting.DefaultValue, setting.Min, setting.Max);
}

/// <summary>What a model is for: a finished policy, or an intermediate (checkpoint export, curriculum lesson).</summary>
public enum ModelLevel : byte { Final = 0, Intermediate = 1 }

/// <summary>
/// The <c>.rlmodel</c> JSON header: observations, actions (with heads), graph (nodes with weight blocks),
/// signature, settings, weight count, what it was trained under (when known), metadata. The graph is the only computation: the observation
/// normalizer is a graph fragment, a Gaussian's log std a trained <c>constant</c> node. <see cref="Blocks"/> maps
/// each weight path (<c>node.param</c>) to its values in the file.
/// </summary>
public sealed record ModelHeader(
    int Version,
    ObservationSpec Observations,
    ActionSpec Actions,
    NetworkGraph Graph,
    PolicySignature Signature,
    IReadOnlyList<ModelSetting> Settings,
    int WeightCount,
    ModelLevel Level,
    IReadOnlyDictionary<string, string> Metadata,
    IReadOnlyDictionary<string, (int Offset, int Count)> Blocks,
    TrainingConditions? Training = null);

/// <summary>
/// The file: <c>"GDRL"</c>, u16 LE version, u32 LE header length, UTF-8 JSON header, then float32 LE weights.
/// Readable by C# (<see cref="Read"/>) and GDScript (<c>RLModel</c>).
/// </summary>
public sealed class ModelFile
{
    public static ReadOnlySpan<byte> Magic => "GDRL"u8;
    public const ushort Version = 5;
    const int HeaderOffset = 10;

    public static readonly DiagnosticCode BadMagic = new("model.bad_magic", Severity.Error,
        "The file is not an .rlmodel file.",
        "Pick a model file (.rlmodel) made by GodotRL.");
    public static readonly DiagnosticCode TooNew = new("model.too_new", Severity.Error,
        "The model file was made by a newer GodotRL than this one.",
        "Update the GodotRL plugin, or export the model with this version.");
    public static readonly DiagnosticCode TooOld = new("model.too_old", Severity.Error,
        "The model file was made by an older GodotRL whose format this one no longer reads.",
        "Export the model again from its run (Use Model… on the Runs page), or train again.");
    public static readonly DiagnosticCode Truncated = new("model.truncated", Severity.Error,
        "The model file is cut short.",
        "Export or copy the model again; the file was not written completely.");
    public static readonly DiagnosticCode BadHeader = new("model.bad_header", Severity.Error,
        "A model file's header is damaged or does not match its weights.",
        "Export the model again from its run (Use Model… on the Runs page).");
    public static readonly DiagnosticCode Unreadable = new("model.unreadable", Severity.Error,
        "The model file cannot be read.",
        "Check that the file exists and is a model file, then pick it again.");

    public ModelFile(ModelHeader header, float[] weights)
    {
        Header = header;
        Weights = weights;
    }

    public ModelHeader Header { get; }
    public float[] Weights { get; }

    /// <summary>The values of a constant node; empty when there is none of that id.</summary>
    internal ReadOnlySpan<float> ConstantOf(string node) =>
        Header.Blocks.TryGetValue(node + "." + NN.Layers.ConstantLayer.Value.Name, out var block) ? Block(block.Offset, block.Count).Span : [];

    /// <summary>Weights of block <paramref name="offset"/>/<paramref name="count"/>.</summary>
    public ReadOnlyMemory<float> Block(int offset, int count) => Weights.AsMemory(offset, count);

    public byte[] ToBytes()
    {
        using var stream = new MemoryStream();
        Write(stream);
        return stream.ToArray();
    }

    public void Write(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        var header = HeaderBytes();
        Span<byte> prefix = stackalloc byte[HeaderOffset];
        Magic.CopyTo(prefix);
        BinaryPrimitives.WriteUInt16LittleEndian(prefix[4..], (ushort)Header.Version);
        BinaryPrimitives.WriteUInt32LittleEndian(prefix[6..], (uint)header.Length);
        stream.Write(prefix);
        stream.Write(header);
        if (BitConverter.IsLittleEndian) stream.Write(MemoryMarshal.AsBytes(Weights.AsSpan()));
        else
        {
            Span<byte> value = stackalloc byte[4];
            foreach (float w in Weights)
            {
                BinaryPrimitives.WriteSingleLittleEndian(value, w);
                stream.Write(value);
            }
        }
    }

    public void Write(string path)
    {
        using var stream = File.Create(path);
        Write(stream);
    }

    byte[] HeaderBytes()
    {
        using var stream = new MemoryStream();
        using (var w = new Utf8JsonWriter(stream))
        {
            w.WriteStartObject();
            w.WriteNumber("format", Header.Version);
            w.WriteString("level", Header.Level == ModelLevel.Final ? "final" : "intermediate");
            w.WritePropertyName("observation");
            Header.Observations.WriteJson(w);
            w.WritePropertyName("actions");
            Header.Actions.WriteJson(w);
            w.WritePropertyName("graph");
            Header.Graph.WriteJson(w, Header.Blocks);
            w.WriteStartArray("settings");
            foreach (var s in Header.Settings)
            {
                w.WriteStartObject();
                w.WriteString("name", s.Name);
                w.WriteNumber("default", s.Default);
                if (float.IsFinite(s.Min)) w.WriteNumber("min", s.Min);
                if (float.IsFinite(s.Max)) w.WriteNumber("max", s.Max);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WritePropertyName("signature");
            Header.Signature.WriteJson(w);
            w.WriteNumber("weight_count", Header.WeightCount);
            if (Header.Training is { } training)
            {
                w.WriteStartObject("training");
                training.WriteJson(w);
                w.WriteEndObject();
            }
            w.WriteStartObject("metadata");
            foreach (var (key, value) in Header.Metadata) w.WriteString(key, value);
            w.WriteEndObject();
            w.WriteEndObject();
        }
        return stream.ToArray();
    }

    public static ModelFile? Read(Stream stream, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return FromBytes(copy.ToArray(), diagnostics);
    }

    public static ModelFile? Read(string path, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            diagnostics.Error(Unreadable, path, $"The file cannot be read: {e.Message}");
            return null;
        }
        return FromBytes(bytes, diagnostics);
    }

    /// <summary>The checks of the GDScript reader, in the same order and with the same codes.</summary>
    public static ModelFile? FromBytes(ReadOnlySpan<byte> bytes, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        if (bytes.Length < HeaderOffset) return Fail(diagnostics, Truncated, "", "The data is too short to be an .rlmodel file.");
        if (!bytes[..4].SequenceEqual(Magic)) return Fail(diagnostics, BadMagic, "", "Not an .rlmodel file (bad magic bytes).");
        int version = BinaryPrimitives.ReadUInt16LittleEndian(bytes[4..]);
        if (version > FormatVersion.NewestReadable)
            return Fail(diagnostics, TooNew, "", $"Model format {version} needs a newer GodotRL (this one reads up to {FormatVersion.NewestReadable}).");
        if (version < Version)
            return Fail(diagnostics, TooOld, "", $"Model format {version} is too old (this GodotRL reads {Version}); export the model again.");
        long headerEnd = HeaderOffset + (long)BinaryPrimitives.ReadUInt32LittleEndian(bytes[6..]);
        if (headerEnd > bytes.Length) return Fail(diagnostics, Truncated, "", "The header runs past the end of the file.");
        int weightBytes = bytes.Length - (int)headerEnd;
        if (weightBytes % 4 != 0) return Fail(diagnostics, Truncated, "", "The weight data ends inside a value.");

        ModelHeader header;
        try
        {
            using var document = JsonDocument.Parse(bytes[HeaderOffset..(int)headerEnd].ToArray());
            header = ReadHeader(HeaderJson.Object(document.RootElement, ""), diagnostics);
        }
        catch (JsonException)
        {
            return Fail(diagnostics, BadHeader, "", "The header is not a JSON object.");
        }
        catch (DiagnosticException e)
        {
            diagnostics.AddRange(e.Diagnostics);
            return null;
        }
        if (diagnostics.HasErrors) return null;
        if (header.Version != version) return Fail(diagnostics, BadHeader, "format", $"The header says format {header.Version}, the file {version}.");
        int values = weightBytes / 4;
        if (values < header.WeightCount) return Fail(diagnostics, Truncated, "", $"The file holds {values} of the {header.WeightCount} weights.");
        if (values > header.WeightCount) return Fail(diagnostics, BadHeader, "", $"The file holds {values} weights, the header names {header.WeightCount}.");
        if (!CheckBlocks(header, diagnostics)) return null;

        var weights = new float[values];
        var raw = bytes[(int)headerEnd..];
        if (BitConverter.IsLittleEndian) MemoryMarshal.Cast<byte, float>(raw).CopyTo(weights);
        else for (int i = 0; i < values; i++) weights[i] = BinaryPrimitives.ReadSingleLittleEndian(raw[(i * 4)..]);
        return new ModelFile(header, weights);
    }

    static ModelHeader ReadHeader(HeaderJson data, DiagnosticList diagnostics)
    {
        int version = data.Whole("format");
        string level = data.Text("level", "final")!;
        var observations = ObservationSpec.ReadJson(data.Child("observation").Element, diagnostics);
        var actions = ActionSpec.ReadJson(data.Value("actions"), diagnostics);
        var blocks = new Dictionary<string, (int Offset, int Count)>(StringComparer.Ordinal);
        var graph = NetworkGraph.Read(data.Child("graph"), blocks);
        var settings = data.Objects("settings", required: false)
            .Select(s => new ModelSetting(s.Text("name"), s.Number("default"), s.Number("min", float.NegativeInfinity), s.Number("max", float.PositiveInfinity)))
            .ToArray();
        var signature = PolicySignature.ReadJson(data.Child("signature").Element, diagnostics.Under("signature"));
        var metadata = new Dictionary<string, string>(StringComparer.Ordinal);
        if (data.Has("metadata"))
            foreach (var (key, value) in data.Child("metadata").Properties()) metadata[key] = HeaderJson.TextOf(value, "metadata." + key);
        return new ModelHeader(version, observations, actions, graph, signature, settings, data.Whole("weight_count"),
            level == "intermediate" ? ModelLevel.Intermediate : ModelLevel.Final, metadata, blocks,
            data.Has("training") ? TrainingConditions.Read(data.Child("training")) : null);
    }

    /// <summary>Every weight inside the file, owned by exactly one block of a node that exists.</summary>
    static bool CheckBlocks(ModelHeader header, DiagnosticList diagnostics)
    {
        int end = 0;
        foreach (var (path, block) in header.Blocks.OrderBy(b => b.Value.Offset))
        {
            if (block.Offset < end) return Fail(diagnostics, BadHeader, "graph", $"Two weight blocks overlap at weight {block.Offset}.") is not null;
            if (block.Offset > end) return Fail(diagnostics, BadHeader, "graph", $"The weights [{end}, {block.Offset}) belong to no node.") is not null;
            if (block.Count < 1 || block.Offset + block.Count > header.WeightCount)
                return Fail(diagnostics, BadHeader, "graph." + path, $"The block [{block.Offset}, {block.Offset + block.Count}) lies outside the {header.WeightCount} weights.") is not null;
            end = block.Offset + block.Count;
        }
        if (end != header.WeightCount) return Fail(diagnostics, BadHeader, "graph", $"The weights [{end}, {header.WeightCount}) belong to no node.") is not null;
        return true;
    }

    static ModelFile? Fail(DiagnosticList diagnostics, DiagnosticCode code, string path, string message)
    {
        diagnostics.Error(code, path, message);
        return null;
    }
}
