using GodotRL.NN.Graphs;

namespace GodotRL.Tools;

/// <summary>A layer of the tool's model.</summary>
public sealed record LayerRef(GraphNode Node)
{
    public string Id => Node.Id;
    public string Label => Node.Info?.Path is { Length: > 0 } path ? path : Node.Id;
}
