using System.Collections.Generic;
using Godot;
using GodotRL.NN.Graphs;
using GodotRL.NN.Networks;
using GodotRL.NN.Tracing;

namespace GodotRL;

/// <summary>
/// A network written in C# that a behavior's <b>Network</b> field holds: the Godot face of a core
/// <see cref="Network"/>, with its settings as <c>[Export]</c>s. GDScript networks extend <c>RLNetwork</c> instead;
/// both meet the session through <see cref="INetworkDefinition"/>.
/// </summary>
/// <example>
/// <code>
/// [GlobalClass]
/// public sealed partial class ShooterNetwork : RLCsNetwork
/// {
///     [Export] public int Hidden { get; set; } = 128;
///     Mlp _torso = null!;
///     public override void Build() => _torso = new([Hidden, Hidden]);
///     public override Symbol Forward(NetworkInputs obs) => _torso.Forward(obs.Vector);
/// }
/// </code>
/// </example>
[GlobalClass]
public abstract partial class RLCsNetwork : Resource, INetworkDefinition
{
    /// <summary>Which heads share a body; apart means apart weights.</summary>
    [Export] public Sharing Sharing { get; set; } = Sharing.Separate;

    public abstract void Build();
    public abstract Symbol Forward(NetworkInputs inputs);
    public virtual HeadMap? Heads(NetworkInputs inputs) => null;
    public virtual IEnumerable<Rename> Renames() => [];
}
