using Godot;
using GodotRL.Diagnostics;
using GodotRL.Optim;

namespace GodotRL;

/// <summary>
/// The Inspector face of an <see cref="OptimizerConfig"/> kind, offered in an algorithm config's optimizer slot. Each leaf
/// (<c>RLAdamConfig</c>) is generated from the kind's <c>[Hyper]</c> properties by Codegen and committed; a test fails when it
/// is stale. The algorithm config's own check covers the values, so a leaf in a slot is not checked on its own.
/// </summary>
[GlobalClass]
public abstract partial class RLOptimizerConfig : Resource, IConfigLeaf<OptimizerConfig>
{
    /// <summary>The core config with the Inspector's values, unchecked.</summary>
    public OptimizerConfig ToCore(DiagnosticList diagnostics) => CreateCore(diagnostics);

    /// <summary>Generated per leaf: the record with every exported value.</summary>
    protected abstract OptimizerConfig CreateCore(DiagnosticList diagnostics);
}
