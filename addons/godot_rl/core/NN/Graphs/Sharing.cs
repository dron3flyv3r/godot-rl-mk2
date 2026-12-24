using GodotRL.Discovery;

namespace GodotRL.NN.Graphs;

/// <summary>
/// Which heads share a body: all (<see cref="Shared"/>), actor apart from critics (<see cref="Separate"/>), or every
/// critic head on a body of its own (<see cref="PerHead"/>: twin Q critics). Each body is its own trace of the network's
/// <c>forward()</c>, so apart means apart weights. Mirrored as <c>RLNetwork.RLSharing</c>.
/// </summary>
[GdMirror("res://addons/godot_rl/runtime/network/rl_network.gd", Member = "RLSharing")]
public enum Sharing : byte { Shared = 0, Separate = 1, PerHead = 2 }
