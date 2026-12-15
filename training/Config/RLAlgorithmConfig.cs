using System;
using Godot;
using GodotRL.Config;

namespace GodotRL.Training.Config;

/// <summary>
/// The Inspector face of an <see cref="AlgorithmConfig"/>. Each leaf (<c>RLPpoConfig</c>) is generated from the
/// config record's <c>[Hyper]</c> properties by Codegen and committed; a test fails when it is stale.
/// </summary>
[GlobalClass]
public abstract partial class RLAlgorithmConfig : Resource
{
    /// <summary>The core config with the Inspector's values.</summary>
    public abstract AlgorithmConfig ToConfig();
}
