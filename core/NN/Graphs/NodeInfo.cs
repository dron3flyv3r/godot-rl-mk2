using GodotRL.Keys;

namespace GodotRL.NN.Graphs;

/// <summary>
/// Whether a node is part of the body a network script wrote, a head the plugin added for the algorithm, or input
/// preprocessing export put in front of the network (a normalizer; in model files only, every stream reads it).
/// </summary>
public enum GraphPart : byte { Body = 0, Head = 1, Preprocessing = 2 }

/// <summary>Where a traced node was called in the network's script: its file (a <c>res://</c> path or a C# file) and line.</summary>
public sealed record SourceLocation(string File, int Line)
{
    public override string ToString() => $"{File}:{Line}";
}

/// <summary>
/// What the viewer and the trainer know about a traced node, beyond its layer: its module path in the network script
/// (<c>torso.layers.0</c>), its stream (<c>actor</c>, <c>critic</c>, <c>shared</c>, or a head's own), whether the plugin added
/// it, its branch group (which optimizer trains it) and the line that made it. Not part of the network hash.
/// </summary>
public sealed record NodeInfo(string Path, string Stream, GraphPart Part, BranchGroup Branch, SourceLocation? Source = null);
