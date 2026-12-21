using System.Globalization;
using Godot;
using GodotRL.Training.Stopping;

namespace GodotRL;

/// <summary>
/// Ends training once the mean reward of the recent episodes (the Academy's Progress Episodes) reaches
/// <see cref="Reward"/>. With a curriculum only the last lesson counts, unless <see cref="AnyLesson"/>.
/// </summary>
[GlobalClass]
public partial class RLStopAtReward : RLStopCondition
{
    /// <summary>The mean reward of the recent episodes that ends training.</summary>
    [Export] public double Reward { get; set; } = 1;
    /// <summary>A reward reached in any lesson of a curriculum ends training, not only one in the last lesson.</summary>
    [Export] public bool AnyLesson { get; set; }

    bool Usable => float.IsFinite((float)Reward);

    protected override void ConfigureCondition(RunSetup setup)
    {
        if (!Usable)
            setup.Diagnostics.Error(StopCodes.BadValue, Name,
                string.Create(CultureInfo.InvariantCulture, $"{Name}'s reward is {Reward}, not a usable number; set a reward."));
    }

    protected internal override StopCondition? CreateCondition() => Usable ? new RewardReached((float)Reward, AnyLesson) : null;
}
