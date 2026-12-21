using System.Collections.Generic;
using GodotRL.NN.Layers;

namespace GodotRL.NN.Networks;

/// <summary>One node the plugin adds for a head: id, settings and the ids it reads.</summary>
public sealed record HeadNode(string Id, LayerSettings Settings, IReadOnlyList<string> Inputs);
