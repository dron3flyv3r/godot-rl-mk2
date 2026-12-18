using System.Collections.Generic;
using GodotRL.Distributed.Layout;

namespace GodotRL.Distributed.Status;

/// <summary>A calibration in progress: which trial of how many, for how long, the layouts measured so far and the one measuring now.</summary>
public sealed class CalibrationStatus
{
    public int Trial { get; set; }
    public int Trials { get; set; }
    public double ElapsedSeconds { get; set; }
    public List<CalibrationTrial> Results { get; } = new();
    public WorkerLayout? Measuring { get; set; }
}
