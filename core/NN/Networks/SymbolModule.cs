using System;
using System.Runtime.CompilerServices;
using GodotRL.NN.Tracing;

namespace GodotRL.NN.Networks;

/// <summary>
/// A module with one input and one output: what <see cref="Sequential"/> chains and composites are made of. Write
/// <see cref="Compute"/>; call <see cref="Forward"/>, which runs it in the module's scope, so the operators it records
/// are named under the module's path (<c>torso.block.add_0</c>), as <c>Module.Forward</c> runs <c>Compute</c>.
/// </summary>
/// <example>
/// <code>
/// sealed class ResidualBlock(int width) : SymbolModule
/// {
///     Linear _a = null!, _b = null!;
///     protected override void Build() { _a = new(width); _b = new(width); }
///     protected override Symbol Compute(Symbol x) => (x + _b.Forward(_a.Forward(x).Relu())).Relu();
/// }
/// </code>
/// </example>
public abstract class SymbolModule : NetworkModule
{
    public Symbol Forward(Symbol x, [CallerFilePath] string callerFile = "", [CallerLineNumber] int callerLine = 0)
    {
        ArgumentNullException.ThrowIfNull(x);
        using (TraceRecorder.Active.Calling(this, NetworkLayer.SourceAt(callerFile, callerLine))) return Compute(x);
    }

    /// <summary>What the module records for <paramref name="x"/>: layer calls and operators.</summary>
    protected abstract Symbol Compute(Symbol x);
}
