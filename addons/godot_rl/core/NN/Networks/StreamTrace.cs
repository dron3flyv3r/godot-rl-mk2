using System.Collections.Generic;
using GodotRL.Keys;
using GodotRL.NN.Graphs;

namespace GodotRL.NN.Networks;

/// <summary>
/// One recorded stream: its nodes in call order (ids already carry the stream prefix, each with its
/// <see cref="NodeInfo"/>), the input ids it read, and either the features node (the tracer adds the heads) or every
/// head's node (the script's <c>heads()</c>). Renames are the script's, as paths.
/// </summary>
public sealed record StreamTrace(
    IReadOnlyList<GraphNode> Nodes,
    IReadOnlyList<string> InputsRead,
    string? Features,
    IReadOnlyDictionary<Head, string>? Heads,
    IReadOnlyList<PathRename> Renames);
