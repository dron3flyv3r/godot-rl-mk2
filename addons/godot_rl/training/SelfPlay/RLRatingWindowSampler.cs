using Godot;
using GodotRL.SelfPlay;

namespace GodotRL;

/// <summary>Prefers saved versions about as strong as the agent is now, so few matches are too easy or too hard.</summary>
[GlobalClass]
public partial class RLRatingWindowSampler : RLOpponentSampler
{
    /// <summary>How far off a version may be: its chance halves for every this many rating points.</summary>
    [Export(PropertyHint.Range, "10,1000,10,or_greater")] public float Window { get; set; } = 200f;

    protected internal override OpponentSampler? Create(RunSetup setup)
    {
        if (float.IsFinite(Window) && Window > 0f) return new RatingWindowSampler(Window);
        setup.Diagnostics.Error(SelfPlayCodes.BadValue, nameof(RLRatingWindowSampler), "The sampler's Window must be above 0.");
        return null;
    }
}
