using System;
using System.Collections.Generic;
using System.IO;
using GodotRL.Actions;
using GodotRL.Diagnostics;
using GodotRL.NN.Graphs;
using GodotRL.Observations;

namespace GodotRL.Models;

/// <summary>Which settings a model exposes at inference, with defaults and limits.</summary>
public sealed record ModelSetting(string Name, float Default, float Min, float Max);

/// <summary>What a model is for: a finished policy, or an intermediate (checkpoint export, curriculum lesson).</summary>
public enum ModelLevel : byte { Final = 0, Intermediate = 1 }

/// <summary>
/// The <c>.rlmodel</c> JSON header: observations, actions (with heads), graph (nodes with weight blocks),
/// signature, settings, weight count, metadata. The graph is the only computation: the observation
/// normalizer is a graph fragment, a Gaussian's log std a trained <c>constant</c> node.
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
    IReadOnlyDictionary<string, string> Metadata);

/// <summary>
/// The file: <c>"GDRL"</c>, u16 LE version, u32 LE header length, UTF-8 JSON header, then float32 LE weights.
/// Readable by C# (<see cref="Read"/>) and GDScript (<c>RLModel</c>).
/// </summary>
public sealed class ModelFile
{
    public static ReadOnlySpan<byte> Magic => "GDRL"u8;
    public const ushort Version = 5;

    public static readonly DiagnosticCode BadMagic = new("model.bad_magic");
    public static readonly DiagnosticCode TooNew = new("model.too_new");
    public static readonly DiagnosticCode TooOld = new("model.too_old");
    public static readonly DiagnosticCode Truncated = new("model.truncated");
    public static readonly DiagnosticCode BadHeader = new("model.bad_header");
    public static readonly DiagnosticCode Unreadable = new("model.unreadable");

    public ModelFile(ModelHeader header, float[] weights)
    {
        Header = header;
        Weights = weights;
    }

    public ModelHeader Header { get; }
    public float[] Weights { get; }

    /// <summary>Weights of block <paramref name="offset"/>/<paramref name="count"/>.</summary>
    public ReadOnlyMemory<float> Block(int offset, int count) => Weights.AsMemory(offset, count);

    public void Write(Stream stream) => throw new NotImplementedException();
    public void Write(string path) => throw new NotImplementedException();
    public static ModelFile? Read(Stream stream, DiagnosticList diagnostics) => throw new NotImplementedException();
    public static ModelFile? Read(string path, DiagnosticList diagnostics) => throw new NotImplementedException();
}
