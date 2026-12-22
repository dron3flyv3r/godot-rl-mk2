using Godot;
using GodotRL.Config;
using GodotRL.Diagnostics;

namespace GodotRL;

/// <summary>
/// The method that turns rewards into a better policy, with its settings. Make one of its kinds (<c>RLPpoConfig</c>,
/// <c>RLA2cConfig</c>, <c>RLSacConfig</c>) and set it as <b>Default Algorithm</b> on the <c>RLAcademy</c>, or as
/// <b>Algorithm</b> on one behavior.
/// <para>
/// The Inspector face of an <see cref="AlgorithmConfig"/>. Each leaf (<c>RLPpoConfig</c>) is generated from the
/// config record's <c>[Hyper]</c> properties by Codegen and committed; a test fails when it is stale.
/// </para>
/// </summary>
[GlobalClass]
public abstract partial class RLAlgorithmConfig : Resource, IConfigLeaf<AlgorithmConfig>
{
    /// <summary>The C# config with the Inspector's values, checked. Problems are added to <paramref name="diagnostics"/>.</summary>
    public AlgorithmConfig ToCore(DiagnosticList diagnostics)
    {
        var core = CreateCore(diagnostics);
        core.Check(diagnostics);
        return core;
    }

    /// <summary>
    /// Builds the C# config from the settings. Override it in a subclass of a kind to add what the Inspector cannot say,
    /// such as a network made in code.
    /// </summary>
    protected abstract AlgorithmConfig CreateCore(DiagnosticList diagnostics);
}
