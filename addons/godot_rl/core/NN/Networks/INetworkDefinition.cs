using System.Collections.Generic;
using GodotRL.NN.Graphs;
using GodotRL.NN.Tracing;

namespace GodotRL.NN.Networks;

/// <summary>
/// What the tracer needs from a network script: the core's <see cref="Network"/>, or a Godot resource that cannot
/// inherit it (<c>RLCsNetwork</c>). Its module fields are found on the implementing object.
/// </summary>
public interface INetworkDefinition
{
    Sharing Sharing { get; }
    /// <summary>Makes the network's own modules; called once per trace, after its settings are final.</summary>
    void Build();
    /// <summary>The body: features the plugin puts the algorithm's heads on.</summary>
    Symbol Forward(NetworkInputs inputs);
    /// <summary>Every head itself, replacing <see cref="Forward"/> and the plugin's heads; null to use <see cref="Forward"/>.</summary>
    HeadMap? Heads(NetworkInputs inputs);
    /// <summary>Old module paths of renamed fields, so models trained before the rename still load.</summary>
    IEnumerable<Rename> Renames();
}
