using System;

namespace GodotRL.Discovery;

/// <summary>
/// A descriptor with a config record behind it: an algorithm, a kind of optimizer. Each gets a generated Inspector resource
/// (<c>RLPpoConfig</c>, <c>RLAdamConfig</c>) that derives from its family's hand-written base (<c>RLAlgorithmConfig</c>,
/// <c>RLOptimizerConfig</c>). A new family is a new direct subclass of this one.
/// </summary>
public abstract class ConfigKind : Descriptor
{
    /// <summary>The concrete record the Inspector resource builds.</summary>
    public abstract Type ConfigType { get; }
    /// <summary>The abstract record the family's kinds share (<c>AlgorithmConfig</c>).</summary>
    public abstract Type FamilyType { get; }
    /// <summary>The generated Inspector resource: <c>"RL" + ConfigType.Name</c> (RLPpoConfig).</summary>
    public string LeafName => "RL" + ConfigType.Name;
    /// <summary>The Inspector resource every leaf of the family derives from: <c>"RL" + FamilyType.Name</c>.</summary>
    public string LeafBase => "RL" + FamilyType.Name;
}
