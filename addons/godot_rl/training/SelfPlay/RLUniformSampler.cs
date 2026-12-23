using Godot;
using GodotRL.SelfPlay;

namespace GodotRL;

/// <summary>Every saved version is as likely as the others. What <see cref="RLSelfPlay"/> does without a sampler.</summary>
[GlobalClass]
public partial class RLUniformSampler : RLOpponentSampler
{
    protected internal override OpponentSampler Create(RunSetup setup) => new UniformSampler();
}
