using System.Collections.Generic;
using Godot;
using GodotRL.NN.Graphs;
using GodotRL.NN.Networks;
using GodotRL.NN.Tracing;

namespace GodotRL;

/// <summary>
/// A network you write in C# and put on a behavior's <b>Network</b> field: make the layers in <c>Build()</c> and
/// connect them in <c>Forward()</c>. Its <c>[Export]</c> properties are its settings in the Inspector.
/// <para>
/// The Godot face of a core <see cref="Network"/>. GDScript networks extend <c>RLNetwork</c> instead; both meet the
/// session through <see cref="INetworkDefinition"/>.
/// </para>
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
    /// <summary>Whether the actor and the critic have their own layers. A network with its own heads ignores it.</summary>
    [Export] public Sharing Sharing { get; set; } = Sharing.Separate;

    /// <summary>Make the layers here and keep each one in a field.</summary>
    public abstract void Build();
    /// <summary>Connect the layers here and return what the last one gives.</summary>
    public abstract Symbol Forward(NetworkInputs inputs);
    /// <summary>Override to make the last layers yourself; null (the default) lets GodotRL add them.</summary>
    public virtual HeadMap? Heads(NetworkInputs inputs) => null;
    /// <summary>One <c>Rename</c> for each field you renamed, so a stopped run still resumes.</summary>
    public virtual IEnumerable<Rename> Renames() => [];
}
