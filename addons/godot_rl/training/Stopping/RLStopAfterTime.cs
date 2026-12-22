using System.Globalization;
using Godot;
using GodotRL.Training.Stopping;

namespace GodotRL;

/// <summary>Ends training once a session has run for <see cref="Minutes"/> of wall time.</summary>
[GlobalClass]
public partial class RLStopAfterTime : RLStopCondition
{
    /// <summary>Minutes of real time to train for at most, counting the time before a resume.</summary>
    [Export(PropertyHint.Range, "0.1,1440,0.1,or_greater,suffix:min")]
    public double Minutes { get; set; } = 60;

    bool Usable => double.IsFinite(Minutes) && Minutes > 0;

    protected override void ConfigureCondition(RunSetup setup)
    {
        if (!Usable)
            setup.Diagnostics.Error(StopCodes.BadValue, Name,
                string.Create(CultureInfo.InvariantCulture, $"{Name}'s minutes are {Minutes}; set a number above 0."));
    }

    protected internal override StopCondition? CreateCondition() => Usable ? new TimeElapsed(Minutes) : null;
}
