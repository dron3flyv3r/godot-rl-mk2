using System.Collections.Generic;
using GodotRL.NN.Graphs;
using GodotRL.NN.Tracing;

namespace GodotRL.NN.Networks;

/// <summary>
/// A network written in C#: make the layers in <see cref="NetworkModule.Build"/>, wire them in <see cref="Forward"/>.
/// <c>forward</c> runs once, on <see cref="Symbol"/>s, and what it records is the network. A network converts to a
/// <see cref="Policies.PolicySource"/>.
/// </summary>
/// <example>
/// <code>
/// sealed class Shooter : Network
/// {
///     Mlp _torso = null!;
///     protected override void Build() => _torso = new([128, 128]);
///     public override Symbol Forward(NetworkInputs obs) => _torso.Forward(obs.Vector);
/// }
/// </code>
/// </example>
public abstract class Network : NetworkModule, INetworkDefinition
{
    public Sharing Sharing { get; init; } = Sharing.Separate;
    /// <summary>The network in a few words, as the editor describes an algorithm's default ("MLP 64, 64, tanh").</summary>
    public virtual string Summary => GetType().Name;

    public abstract Symbol Forward(NetworkInputs inputs);
    public virtual HeadMap? Heads(NetworkInputs inputs) => null;
    public virtual IEnumerable<Rename> Renames() => [];

    void INetworkDefinition.Build() => Build();
}
