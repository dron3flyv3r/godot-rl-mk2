using System.Globalization;
using Godot;
using GodotRL.Training.Stopping;

namespace GodotRL;

/// <summary>
/// Ends training once the mean reward of the recent episodes (the Academy's Progress Episodes) reaches
/// <see cref="Reward"/>.
/// <para>With a curriculum only the last lesson counts, unless <see cref="AnyLesson"/>.</para>
/// </summary>
[GlobalClass]
public partial class RLStopAtReward : RLStopCondition
{
    /// <summary>Training ends once the mean reward is at least this.</summary>
    [Export] public double Reward { get; set; } = 1;
    /// <summary>With a curriculum, also stop in an earlier lesson. Off: only the last lesson counts.</summary>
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
