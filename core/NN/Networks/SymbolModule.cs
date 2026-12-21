using GodotRL.NN.Tracing;

namespace GodotRL.NN.Networks;

/// <summary>A module with one input and one output: what <see cref="Sequential"/> chains and composites are made of.</summary>
public abstract class SymbolModule : NetworkModule
{
    public abstract Symbol Forward(Symbol x);
}
