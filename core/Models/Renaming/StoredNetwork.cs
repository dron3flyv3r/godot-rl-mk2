using System;
using System.IO;
using System.Text;
using System.Text.Json;
using GodotRL.Diagnostics;
using GodotRL.NN.Graphs;
using GodotRL.State;

namespace GodotRL.Models.Renaming;

/// <summary>
/// The policy's whole graph (every head, with its info) as each checkpoint saves it under <see cref="StateName"/>, so a
/// checkpoint saved before a rename is read under today's names (<see cref="CheckpointRenaming"/>). Loading reads
/// nothing back: the graph that trains is always today's.
/// </summary>
public sealed class StoredNetwork(NetworkGraph graph) : IStateful
{
    public const string StateName = "network";
    const string GraphKey = "graph";

    public NetworkGraph Graph { get; } = graph ?? throw new ArgumentNullException(nameof(graph));

    public void Save(StateWriter w)
    {
        ArgumentNullException.ThrowIfNull(w);
        using var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream)) Graph.WriteJson(json);
        w.Text(GraphKey, Encoding.UTF8.GetString(stream.ToArray()));
    }

    public void Load(StateReader r)
    {
        ArgumentNullException.ThrowIfNull(r);
        r.Text(GraphKey);
    }

    /// <summary>The graph a saved state holds at its root's <see cref="StateName"/>; null when it holds none (or none that reads).</summary>
    public static NetworkGraph? Read(StateReader state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var part = state.Child(StateName);
        if (!part.Has(GraphKey)) return null;
        try
        {
            using var json = JsonDocument.Parse(part.Text(GraphKey));
            var problems = new DiagnosticList();
            var graph = NetworkGraph.ReadJson(json.RootElement, problems);
            return problems.HasErrors ? null : graph;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
