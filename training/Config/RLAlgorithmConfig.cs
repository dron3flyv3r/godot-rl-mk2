using System;
using Godot;
using GodotRL.Config;
using GodotRL.Diagnostics;

namespace GodotRL;

/// <summary>
/// The Inspector face of an <see cref="AlgorithmConfig"/>. Each leaf (<c>RLPpoConfig</c>) is generated from the
/// config record's <c>[Hyper]</c> properties by Codegen and committed; a test fails when it is stale.
/// </summary>
[GlobalClass]
public abstract partial class RLAlgorithmConfig : Resource
{
    /// <summary>The core config with the Inspector's values; problems go to <paramref name="diagnostics"/>.</summary>
    public AlgorithmConfig ToCore(DiagnosticList diagnostics) => throw new NotImplementedException();

    /// <summary>Generated per leaf: the record with every exported value.</summary>
    protected abstract AlgorithmConfig CreateCore(DiagnosticList diagnostics);
}
