using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using GodotRL.Actions;
using GodotRL.Data;
using GodotRL.Diagnostics;
using GodotRL.Inference;
using GodotRL.Keys;
using GodotRL.NN.Graphs;
using GodotRL.NN.Layers;
using GodotRL.Policies;
using GodotRL.Seeding;
using GodotRL.Tensors;

namespace GodotRL.Models;

/// <summary>
/// What export needs from the trained policy: model, observation transform fragments (in transform order),
/// settings, metadata.
/// </summary>
public sealed class ExportContext
{
    public ExportContext(PolicyModel policy, ModelLevel level = ModelLevel.Final)
    {
        Policy = policy;
        Level = level;
    }

    public PolicyModel Policy { get; }
    public ModelLevel Level { get; }
    /// <summary>Each observation transform's <c>ExportObservation</c>, applied in order before the network.</summary>
    public IReadOnlyList<GraphFragment> ObservationFragments { get; init; } = [];
    /// <summary>The per-agent settings the model exposes.</summary>
    public IReadOnlyList<Setting> Settings { get; init; } = [Std.Settings.Temperature];
    /// <summary>What the policy was trained under, written to the header; null when the trainer does not know.</summary>
    public TrainingConditions? Training { get; init; }
    public Dictionary<string, string> Metadata { get; } = new();
}

/// <summary>
/// Observation rows Verify runs: random values in ±<see cref="Spread"/>, plus edge rows (zeros, ±2·spread), from a
/// fixed seed; with masks, random allowed choices (never none) per discrete branch.
/// </summary>
public sealed record VerifyCases(int Rows = 64, ulong Seed = 1, bool IncludeMasks = true)
{
    public float Spread { get; init; } = 3f;
    /// <summary>
    /// The file must also load on the GDScript runtime (web, non-.NET builds): an op it has no kernel for is an
    /// error. Turn off for a model that only ever runs on the C# runtime.
    /// </summary>
    public bool RequireGdScript { get; init; } = true;

    /// <summary>The observation rows: <see cref="Rows"/> random ones, then the edge rows.</summary>
    public float[] Observations(int size, out int rows)
    {
        var rng = new Rng(Seed);
        rows = Rows + 3;
        var values = new float[rows * size];
        for (int i = 0; i < Rows * size; i++) values[i] = (rng.NextFloat() * 2f - 1f) * Spread;
        values.AsSpan((Rows + 1) * size, size).Fill(2f * Spread);
        values.AsSpan((Rows + 2) * size, size).Fill(-2f * Spread);
        return values;
    }

    /// <summary>One mask row per observation row; empty when the layout has no mask entries or masks are off.</summary>
    public byte[] Masks(ActionLayout layout, int rows)
    {
        ArgumentNullException.ThrowIfNull(layout);
        if (!IncludeMasks || layout.MaskSize == 0) return [];
        var rng = new Rng(Seed + 1);
        var masks = new byte[rows * layout.MaskSize];
        masks.AsSpan().Fill(1);
        for (int r = 1; r < rows; r += 2)
            foreach (var slot in layout.Slots)
            {
                if (slot.MaskSize == 0) continue;
                var mask = masks.AsSpan(r * layout.MaskSize + slot.Mask, slot.MaskSize);
                for (int k = 0; k < mask.Length; k++) mask[k] = rng.NextFloat() < 0.5f ? (byte)0 : (byte)1;
                mask[(int)(rng.NextFloat() * mask.Length) % mask.Length] = 1;
            }
        return masks;
    }
}

/// <summary>Largest error per output (head params, deterministic actions) between the training graph and the file.</summary>
public sealed record VerifyReport(float MaxError, string WorstOutput, int WorstRow, DiagnosticList Diagnostics)
{
    public bool Passed => !Diagnostics.HasErrors;
}

/// <summary>
/// Export: lowers the policy to the graph and weights of a <c>.rlmodel</c>. <see cref="Verify"/> runs the file on
/// the C# inference runtime against the training forward pass and checks that the GDScript runtime has a kernel
/// for every op; <see cref="WriteGoldens"/> writes the same cases for the GDScript runtime's conformance test.
/// </summary>
public static class ModelExport
{
    public static readonly DiagnosticCode Mismatch = new("export.mismatch", Severity.Error,
        "The exported model acts unlike the trained policy when checked.",
        "This points at a bug in GodotRL or in an extension, not in your game: report it with the full message.");
    public static readonly DiagnosticCode NotLowerable = new("export.not_lowerable", Severity.Error,
        "The policy cannot be exported to a model file.",
        "Use a network built from a network template or graph; other policies do not export yet.");
    public static readonly DiagnosticCode NoGdScriptKernel = new("export.no_gdscript_kernel", Severity.Warning,
        "The model uses an operation the GDScript runtime cannot run, so it plays only in .NET builds, not on the web.",
        "To ship to the web or a build without .NET, train with layers and activations the GDScript runtime supports.");
    /// <summary>A fragment weight for a node outside the fragment or a parameter its layer lacks, or a parameter left without values.</summary>
    public static readonly DiagnosticCode BadFragmentWeights = new("export.bad_fragment_weights", Severity.Error,
        "Exported network fragments give weights that do not fit their nodes.",
        "This points at a bug in GodotRL or in an extension, not in your game: report it with the full message.");

    /// <summary>Relative tolerance: <c>|a - b| &lt;= Tolerance · (1 + |b|)</c>.</summary>
    public const float Tolerance = 1e-4f;
    /// <summary>The tolerance goldens give the GDScript runtime (it computes in double from float32 weights).</summary>
    public const float GoldenTolerance = 1e-5f;

    /// <summary>
    /// The policy's exported graph with the observation fragments spliced in front, and its weights by node in
    /// graph order. Throws a <see cref="DiagnosticException"/> (also written to <paramref name="diagnostics"/>) when
    /// the policy cannot be lowered.
    /// </summary>
    public static ModelFile Export(ExportContext context, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(diagnostics);
        if (context.Policy is not GraphPolicy policy)
        {
            diagnostics.Error(NotLowerable, "policy", $"{context.Policy.GetType().Name} is not a graph policy; only graph policies export yet.");
            throw new DiagnosticException(diagnostics);
        }
        var values = new Dictionary<string, float[]>(StringComparer.Ordinal);
        foreach (var (path, tensor) in policy.Network.NamedTensors()) values[path] = tensor.ToArray();
        var graph = Splice(policy.Graph, context.ObservationFragments, values, diagnostics);
        if (diagnostics.HasErrors) throw new DiagnosticException(diagnostics);

        var blocks = new Dictionary<string, (int Offset, int Count)>(StringComparer.Ordinal);
        var weights = new List<float>();
        foreach (var node in graph.Nodes)
            foreach (var (path, value) in values.Where(v => v.Key.StartsWith(node.Id + ".", StringComparison.Ordinal)))
            {
                blocks[path] = (weights.Count, value.Length);
                weights.AddRange(value);
            }
        var header = new ModelHeader(ModelFile.Version, policy.Observations, policy.Actions.Spec, graph,
            PolicySignature.Of(policy, context.Settings), context.Settings.Select(ModelSetting.Of).ToArray(), weights.Count,
            context.Level, new Dictionary<string, string>(context.Metadata), blocks, context.Training);
        ReportGdScriptGaps(graph, diagnostics, Severity.Warning);
        return new ModelFile(header, weights.ToArray());
    }

    /// <summary>Each node op (map function, binary function, activation) the GDScript runtime has no kernel for.</summary>
    public static IReadOnlyList<(string Node, OpKind Op)> GdScriptGaps(NetworkGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        return graph.Nodes
            .SelectMany(n => SettingsJson.Of(n.Settings.GetType()).OpsOf(n.Settings).Where(op => !op.HasGdScriptKernel).Select(op => (n.Id, op)))
            .ToArray();
    }

    static void ReportGdScriptGaps(NetworkGraph graph, DiagnosticList diagnostics, Severity severity)
    {
        foreach (var (node, op) in GdScriptGaps(graph))
            diagnostics.Add(new Diagnostic(severity, NoGdScriptKernel, "graph." + node,
                $"The GDScript runtime has no kernel for '{op.Id}': the model runs on the C# runtime only, not in web or non-.NET builds."));
    }

    /// <summary>Each fragment's nodes before the network, the network's (or the previous fragment's) reads of the input rewired to it.</summary>
    static NetworkGraph Splice(NetworkGraph graph, IReadOnlyList<GraphFragment> fragments, Dictionary<string, float[]> values, DiagnosticList diagnostics)
    {
        if (fragments.Count == 0) return graph;
        var ids = new HashSet<string>(graph.Inputs.Select(i => i.Id).Concat(graph.Nodes.Select(n => n.Id)), StringComparer.Ordinal);
        var ends = graph.Inputs.ToDictionary(i => i.Id, i => i.Id, StringComparer.Ordinal);
        var front = new List<GraphNode>();
        var given = new Dictionary<string, FragmentWeight>(StringComparer.Ordinal);
        foreach (var fragment in fragments)
        {
            if (fragment.Nodes.Count == 0) continue;
            string? input = fragment.Nodes.SelectMany(n => n.Inputs).FirstOrDefault(ends.ContainsKey);
            if (input is null)
            {
                diagnostics.Error(NotLowerable, "fragments", $"The fragment ending in '{fragment.Output}' reads no graph input.");
                continue;
            }
            foreach (var node in fragment.Nodes)
            {
                if (!ids.Add(node.Id)) diagnostics.Error(NetworkGraph.BadNode, "fragments." + node.Id, $"Two nodes are named '{node.Id}'.");
                front.Add(node with
                {
                    Inputs = node.Inputs.Select(i => i == input ? ends[input] : i).ToArray(),
                    Info = new NodeInfo(node.Id, "", GraphPart.Preprocessing, BranchGroup.Shared),
                });
            }
            var own = new HashSet<GraphNode>(fragment.Nodes, ReferenceEqualityComparer.Instance);
            foreach (var weight in fragment.Weights ?? [])
            {
                string path = WeightPath(weight);
                if (!own.Contains(weight.Node))
                    diagnostics.Error(BadFragmentWeights, "fragments." + path, $"Names node '{weight.Node.Id}', which is not in the fragment ending in '{fragment.Output}'.");
                else if (!given.TryAdd(path, weight))
                    diagnostics.Error(BadFragmentWeights, "fragments." + path, "Has values twice.");
            }
            ends[input] = fragment.Output;
        }
        var frontGraph = new NetworkGraph(graph.Inputs, front, []);
        if (!diagnostics.HasErrors) CheckFragmentWeights(frontGraph, given, values, diagnostics);
        var nodes = front.Concat(graph.Nodes.Select(n => n with { Inputs = n.Inputs.Select(i => ends.GetValueOrDefault(i, i)).ToArray() }));
        return new NetworkGraph(graph.Inputs, nodes.ToArray(), graph.Outputs) { Sharing = graph.Sharing };
    }

    static string WeightPath(FragmentWeight weight) => weight.Node.Id + "." + weight.Param.Name;

    /// <summary>Matches the given weights against the parameters the fragment nodes' layers declare, and adds them to <paramref name="values"/>.</summary>
    static void CheckFragmentWeights(NetworkGraph front, Dictionary<string, FragmentWeight> given, Dictionary<string, float[]> values, DiagnosticList diagnostics)
    {
        GraphNetwork network;
        try
        {
            network = new GraphNetwork(front);
        }
        catch (DiagnosticException e)
        {
            diagnostics.AddRange(e.Diagnostics);
            return;
        }
        foreach (var (path, tensor) in network.NamedTensors())
        {
            if (!given.Remove(path, out var weight))
                diagnostics.Error(BadFragmentWeights, "fragments." + path, "The fragment gives this parameter no values.");
            else if (weight.Values.Length != tensor.Size)
                diagnostics.Error(BadFragmentWeights, "fragments." + path, $"Holds {weight.Values.Length} values; the node needs {tensor.Size}.");
            else
                values[path] = weight.Values;
        }
        foreach (var (path, weight) in given)
            diagnostics.Error(BadFragmentWeights, "fragments." + path, $"The '{weight.Node.Layer.Id}' layer has no parameter '{weight.Param.Name}'.");
    }

    /// <summary>
    /// Runs <paramref name="cases"/> through the file on the C# runtime and through the training forward pass (the
    /// file's observation fragment nodes as training layers, then <paramref name="policy"/>), comparing the policy
    /// parameter rows and the deterministic actions with the masks applied (two choices the head calls a greedy tie on the
    /// training parameters, <see cref="ActionHeadKind.GreedyTie"/>, are both right); memory starts fresh. A difference is <c>export.mismatch</c>.
    /// </summary>
    public static VerifyReport Verify(ModelFile model, PolicyModel policy, VerifyCases cases)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(cases);
        var diagnostics = new DiagnosticList();
        ReportGdScriptGaps(model.Header.Graph, diagnostics, cases.RequireGdScript ? Severity.Error : Severity.Warning);
        Policy runtime;
        try
        {
            runtime = Policy.From(model, diagnostics);
        }
        catch (DiagnosticException)
        {
            return new VerifyReport(float.PositiveInfinity, "model", -1, diagnostics);
        }
        var layout = runtime.Layout;
        var observations = cases.Observations(model.Header.Observations.TotalSize, out int rows);
        var masks = cases.Masks(layout, rows);
        var expected = TrainingParameters(model, policy, observations, rows);

        var parameters = new float[rows * layout.ParameterSize];
        runtime.Parameters(observations, rows, parameters);
        var worst = new Worst();
        for (int i = 0; i < parameters.Length; i++)
            worst.Offer(parameters[i], expected[i], $"parameters[{i % layout.ParameterSize}]", i / layout.ParameterSize);

        var actions = new float[rows * layout.ValueSize];
        var freshState = new float[rows * runtime.StateSize];
        runtime.Graph.ResetState(freshState, rows);
        runtime.Act(observations, masks, freshState, new float[freshState.Length], rows, ActMode.Deterministic, new Rng(cases.Seed), actions);
        var expectedActions = TrainingActions(layout, expected, masks, rows);
        for (int r = 0; r < rows; r++)
            foreach (var slot in layout.Slots)
                for (int k = 0; k < slot.ValueSize; k++)
                {
                    int i = r * layout.ValueSize + slot.Value + k;
                    string output = $"actions.{layout.Spec.Branches[slot.Index].Name ?? slot.Index.ToString(CultureInfo.InvariantCulture)}[{k}]";
                    var trainingParameters = expected.AsSpan(r * layout.ParameterSize + slot.Params, slot.ParamSize);
                    if (slot.Head.GreedyTie(trainingParameters, slot, k, actions[i], expectedActions[i], TieTolerance))
                        continue;
                    if (slot.Head.Caps.HasFlag(HeadCaps.Discrete) ? actions[i] != expectedActions[i] : !Close(actions[i], expectedActions[i]))
                        diagnostics.Error(Mismatch, output, $"Row {r}: the file acts {actions[i]}, training {expectedActions[i]}.");
                    worst.Offer(actions[i], expectedActions[i], output, r);
                }
        if (worst.Error > Tolerance)
            diagnostics.Error(Mismatch, worst.Output, $"Row {worst.Row}: off by {worst.Error} (relative tolerance {Tolerance}).");
        return new VerifyReport(worst.Error, worst.Output, worst.Row, diagnostics);
    }

    static bool Close(float actual, float expected) => MathF.Abs(actual - expected) <= Tolerance * (1f + MathF.Abs(expected));

    static readonly Testing.Tolerance TieTolerance = new(Tolerance, Tolerance);

    /// <summary>The largest relative error seen.</summary>
    sealed class Worst
    {
        public float Error;
        public string Output = "";
        public int Row = -1;

        public void Offer(float actual, float expected, string output, int row)
        {
            float error = MathF.Abs(actual - expected) / (1f + MathF.Abs(expected));
            if (float.IsNaN(error)) error = float.PositiveInfinity;
            if (error <= Error && Row >= 0) return;
            Error = error;
            Output = output;
            Row = row;
        }
    }

    /// <summary>The policy head's rows from the training modules: fragment nodes (weights from the file), then the policy.</summary>
    static float[] TrainingParameters(ModelFile model, PolicyModel policy, float[] observations, int rows)
    {
        using var noGrad = Autograd.NoGrad();
        var input = Tensor.From(observations, rows, model.Header.Observations.TotalSize);
        input = ThroughFragments(model, policy, input);
        return policy.Forward(new PolicyInput(input, Heads: [Std.Heads.Policy]))[Std.Heads.Policy].ToArray();
    }

    /// <summary>The observation after the file's fragment nodes (the nodes the policy graph does not have), run as training layers.</summary>
    static Tensor ThroughFragments(ModelFile model, PolicyModel policy, Tensor observations)
    {
        var graph = model.Header.Graph;
        var fragment = graph.Nodes.Where(n => policy.Graph.FindNode(n.Id) is null).ToArray();
        if (fragment.Length == 0) return observations;
        var network = new GraphNetwork(new NetworkGraph(graph.Inputs, fragment, []));
        foreach (var (path, tensor) in network.NamedTensors())
            if (model.Header.Blocks.TryGetValue(path, out var block)) tensor.Write(model.Block(block.Offset, block.Count).Span);
        var inputs = new Tensor[graph.Inputs.Count];
        for (int i = 0, at = 0; i < inputs.Length; at += graph.Inputs[i].Shape.Size, i++)
            inputs[i] = observations.SliceLast(at, graph.Inputs[i].Shape.Size);
        network.Forward(new GraphNetworkInput(inputs.Length == 1 ? new LayerInputs(inputs[0]) : new LayerInputs(inputs)));
        var parts = new Tensor[graph.Inputs.Count];
        for (int i = 0; i < parts.Length; i++) parts[i] = network.ValueOf(PolicyReadOf(graph, policy.Graph, graph.Inputs[i].Id))!;
        return parts.Length == 1 ? parts[0] : Tensor.Concat(parts);
    }

    /// <summary>What the file's network reads where the policy graph reads <paramref name="input"/>.</summary>
    static string PolicyReadOf(NetworkGraph file, NetworkGraph policyGraph, string input)
    {
        foreach (var node in policyGraph.Nodes)
            for (int i = 0; i < node.Inputs.Count; i++)
                if (node.Inputs[i] == input) return file.FindNode(node.Id)!.Inputs[i];
        return input;
    }

    /// <summary>Training's deterministic actions: the distribution's mode with the masks, in agent units.</summary>
    static float[] TrainingActions(ActionLayout layout, float[] parameters, byte[] masks, int rows)
    {
        using var noGrad = Autograd.NoGrad();
        Tensor? mask = null;
        if (masks.Length > 0)
        {
            var values = new float[masks.Length];
            for (int i = 0; i < values.Length; i++) values[i] = masks[i];
            mask = Tensor.From(values, rows, layout.MaskSize);
        }
        var distribution = new ActionDistribution(layout, Tensor.From(parameters, rows, layout.ParameterSize), new HeadInputs(mask, null));
        var stored = distribution.Mode().ToArray();
        var agent = new float[rows * layout.ValueSize];
        layout.ToAgent(stored, agent, rows);
        return agent;
    }

    /// <summary>
    /// Writes <paramref name="path"/> (<c>&lt;name&gt;.golden.json</c>) and the model next to it (<c>&lt;name&gt;.rlmodel</c>):
    /// the cases' observation rows and masks with the C# runtime's parameter rows and deterministic actions.
    /// </summary>
    public static void WriteGoldens(ModelFile model, VerifyCases cases, string path)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(cases);
        var runtime = Policy.From(model, new DiagnosticList());
        var layout = runtime.Layout;
        var observations = cases.Observations(model.Header.Observations.TotalSize, out int rows);
        var masks = cases.Masks(layout, rows);
        var parameters = new float[rows * layout.ParameterSize];
        runtime.Parameters(observations, rows, parameters);
        var actions = new float[rows * layout.ValueSize];
        var freshState = new float[rows * runtime.StateSize];
        runtime.Graph.ResetState(freshState, rows);
        runtime.Act(observations, masks, freshState, new float[freshState.Length], rows, ActMode.Deterministic, new Rng(cases.Seed), actions);
        model.Write(GoldenWriter.ModelPath(path));
        GoldenWriter.Write(path, model, observations, masks, rows, parameters, actions, GoldenTolerance);
    }
}

/// <summary>
/// The golden file the GDScript runtime must pass: JSON with the model path, observation rows, masks,
/// expected parameter rows and expected deterministic actions (agent units), and the tolerance.
/// </summary>
public static class GoldenWriter
{
    public const int Version = 1;
    public const string Suffix = ".golden.json";

    /// <summary><c>&lt;name&gt;.golden.json</c> → <c>&lt;name&gt;</c>.</summary>
    public static string NameOf(string path)
    {
        string file = Path.GetFileName(path ?? throw new ArgumentNullException(nameof(path)));
        return file.EndsWith(Suffix, StringComparison.Ordinal) ? file[..^Suffix.Length] : Path.GetFileNameWithoutExtension(file);
    }

    /// <summary>The model next to a golden: <c>&lt;name&gt;.rlmodel</c> in the same folder.</summary>
    public static string ModelPath(string goldenPath) =>
        Path.Combine(Path.GetDirectoryName(goldenPath) ?? "", NameOf(goldenPath) + ".rlmodel");

    public static void Write(string path, ModelFile model, ReadOnlySpan<float> observations, ReadOnlySpan<byte> masks, int rows,
        ReadOnlySpan<float> parameters, ReadOnlySpan<float> actions, float tolerance)
    {
        ArgumentNullException.ThrowIfNull(model);
        var layout = model.Header.Actions.Layout;
        int observationSize = model.Header.Observations.TotalSize;
        using var stream = File.Create(path);
        using var w = new Utf8JsonWriter(stream, JsonText.Indented);
        w.WriteStartObject();
        w.WriteNumber("golden_version", Version);
        w.WriteString("name", NameOf(path));
        w.WriteString("model", NameOf(path) + ".rlmodel");
        w.WriteNumber("tolerance", tolerance);
        w.WriteNumber("rows", rows);
        w.WriteNumber("observation_size", observationSize);
        w.WriteNumber("mask_size", masks.IsEmpty ? 0 : layout.MaskSize);
        w.WriteNumber("parameter_size", layout.ParameterSize);
        w.WriteNumber("action_size", layout.ValueSize);
        WriteRows(w, "observations", observations, rows, observationSize);
        w.WriteStartArray("masks");
        for (int r = 0; !masks.IsEmpty && r < rows; r++)
        {
            w.WriteStartArray();
            foreach (byte m in masks.Slice(r * layout.MaskSize, layout.MaskSize)) w.WriteNumberValue(m);
            w.WriteEndArray();
        }
        w.WriteEndArray();
        WriteRows(w, "parameters", parameters, rows, layout.ParameterSize);
        WriteRows(w, "actions", actions, rows, layout.ValueSize);
        w.WriteEndObject();
    }

    static void WriteRows(Utf8JsonWriter w, string key, ReadOnlySpan<float> values, int rows, int width)
    {
        w.WriteStartArray(key);
        for (int r = 0; r < rows; r++)
        {
            w.WriteStartArray();
            foreach (float v in values.Slice(r * width, width)) w.WriteNumberValue(v);
            w.WriteEndArray();
        }
        w.WriteEndArray();
    }
}
