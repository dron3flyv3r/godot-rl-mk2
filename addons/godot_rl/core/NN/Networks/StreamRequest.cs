using System.Collections.Generic;
using GodotRL.NN.Graphs;

namespace GodotRL.NN.Networks;

/// <summary>One stream to trace: its name (the node id prefix), the inputs it may read with their shapes, and whether the action is one of them.</summary>
public sealed record StreamRequest(string Stream, IReadOnlyList<GraphInput> Inputs, bool HasAction);
