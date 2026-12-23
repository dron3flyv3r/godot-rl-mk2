using Godot;
using GodotRL.Distributed;
using GodotRL.SelfPlay;

namespace GodotRL;

/// <summary>
/// Changes how a self-play run is rated: a child of <c>RLAcademy</c> beside <see cref="RLSelfPlay"/>. Without it, the same Elo
/// rating runs with the defaults below.
/// </summary>
[GlobalClass]
public partial class RLEloRating : RLAcademyModule
{
    /// <summary>The rating an untrained policy starts at.</summary>
    [Export] public float InitialRating { get; set; } = 1200f;
    /// <summary>The most one match moves the rating of a side; sides played by the same version add up. Higher follows a fast learner better; lower is steadier.</summary>
    [Export(PropertyHint.Range, "1,64,1,or_greater")] public float MaxChange { get; set; } = 16f;

    protected internal override ModulePlacement Placement => ModulePlacement.Training;

    protected internal override void ConfigureRun(RunSetup setup)
    {
        if (MaxChange > 0f && float.IsFinite(InitialRating)) setup.Rating = new EloRating(InitialRating, MaxChange);
        else setup.Diagnostics.Error(SelfPlayCodes.BadValue, Name, $"{Name} needs a finite Initial Rating and a Max Change above 0.");
    }
}
