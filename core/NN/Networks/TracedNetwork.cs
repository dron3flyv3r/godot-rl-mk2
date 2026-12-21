using System.Collections.Generic;
using GodotRL.NN.Graphs;

namespace GodotRL.NN.Networks;

/// <summary>
/// What a trace gives: the graph (bodies and heads, every node with its <see cref="NodeInfo"/>), the renames, and the
/// language of the script they came from.
/// </summary>
public sealed record TracedNetwork(NetworkGraph Graph, IReadOnlyList<PathRename> Renames, NetworkLanguage Language);
