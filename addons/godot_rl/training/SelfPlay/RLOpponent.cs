using System.Globalization;
using Godot;
using GodotRL.SelfPlay;

namespace GodotRL;

/// <summary>
/// An opponent from outside the run, for the Opponents of <see cref="RLSelfPlay"/>. Its rating never moves, so it gives the ratings of
/// the run something to stand on.
/// <para>Write your own by extending this with <see cref="Read"/>.</para>
/// </summary>
[GlobalClass]
public abstract partial class RLOpponent : Resource
{
    /// <summary>How often it is met, against 1 for all saved versions together. 0: never.</summary>
    [Export(PropertyHint.Range, "0,10,0.05,or_greater")] public float Weight { get; set; } = 0.2f;
    /// <summary>How strong it is, on the scale the run starts at 1200. It stays at this.</summary>
    [Export] public float Rating { get; set; } = 1200f;

    /// <summary>What it is called when its resource has no name.</summary>
    internal virtual string KindName => GetType().Name;

    /// <summary>What plays; null, with the reason in <c>setup.Diagnostics</c>, when it cannot.</summary>
    protected internal abstract ListedOpponent? Read(RunSetup setup, string name);

    internal ListedOpponent? ReadChecked(RunSetup setup, string name)
    {
        if (float.IsFinite(Weight) && Weight >= 0f && float.IsFinite(Rating)) return Read(setup, name);
        setup.Diagnostics.Error(SelfPlayCodes.BadValue, name,
            string.Create(CultureInfo.InvariantCulture, $"{name} has weight {Weight} and rating {Rating}; the weight must be 0 or more, the rating a number."));
        return null;
    }
}
