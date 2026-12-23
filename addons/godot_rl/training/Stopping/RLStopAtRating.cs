using System.Globalization;
using Godot;
using GodotRL.Training.Stopping;

namespace GodotRL;

/// <summary>
/// Ends training once a self-play run's rating reaches <see cref="Rating"/>.
/// <para>In self-play the reward says little: a better agent also meets better opponents. The rating does say it. It needs an
/// <see cref="RLSelfPlay"/> node.</para>
/// </summary>
[GlobalClass]
public partial class RLStopAtRating : RLStopCondition
{
    /// <summary>Training ends once the rating is at least this. A new run starts at 1200.</summary>
    [Export] public double Rating { get; set; } = 1600;

    bool Usable => float.IsFinite((float)Rating);

    protected override void ConfigureCondition(RunSetup setup)
    {
        if (!Usable)
            setup.Diagnostics.Error(StopCodes.BadValue, Name,
                string.Create(CultureInfo.InvariantCulture, $"{Name}'s rating is {Rating}, not a usable number; set a rating."));
    }

    protected internal override StopCondition? CreateCondition() => Usable ? new RatingReached((float)Rating) : null;
}
