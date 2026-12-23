using Godot;
using GodotRL.SelfPlay;

namespace GodotRL;

/// <summary>Chooses which saved version an agent meets in <see cref="RLSelfPlay"/>. Write your own in C# by extending this, in GDScript with <see cref="RLSamplerByRule"/>.</summary>
[GlobalClass]
public abstract partial class RLOpponentSampler : Resource
{
    /// <summary>The sampler of one run; null, with the reason in <c>setup.Diagnostics</c>, when the settings cannot be used.</summary>
    protected internal abstract OpponentSampler? Create(RunSetup setup);
}
