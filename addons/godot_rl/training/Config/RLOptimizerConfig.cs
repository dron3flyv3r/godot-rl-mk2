using Godot;
using GodotRL.Diagnostics;
using GodotRL.Optim;

namespace GodotRL;

/// <summary>
/// How the network's numbers are changed in each learning step. It sits in the <b>Optimizer</b> setting of an algorithm;
/// <c>RLAdamConfig</c> is the built-in kind.
/// <para>
/// The Inspector face of an <see cref="OptimizerConfig"/> kind. Each leaf is generated from the kind's <c>[Hyper]</c>
/// properties by Codegen and committed; a test fails when it is stale. The algorithm config's own check covers the
/// values, so a leaf in a slot is not checked on its own.
/// </para>
/// </summary>
[GlobalClass]
public abstract partial class RLOptimizerConfig : Resource, IConfigLeaf<OptimizerConfig>
{
    /// <summary>The C# config with the Inspector's values. The algorithm checks them, not this call.</summary>
    public OptimizerConfig ToCore(DiagnosticList diagnostics) => CreateCore(diagnostics);

    /// <summary>Builds the C# config from the settings. Each kind has one, made by the code generator.</summary>
    protected abstract OptimizerConfig CreateCore(DiagnosticList diagnostics);
}
