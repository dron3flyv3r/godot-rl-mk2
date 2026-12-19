using GodotRL.Distributed.Layout;

namespace GodotRL.MultiProcess;

/// <summary>
/// What the node's Workers and Copies Per Worker settings (or the Train menu's pick for one launch) say about the layout:
/// each number fixed, or left to the layout source (calibration). Two fixed numbers need no source at all.
/// </summary>
public readonly record struct LayoutChoices(int? Workers, int? CopiesPerWorker)
{
    public bool AllFixed => Workers is not null && CopiesPerWorker is not null;

    /// <summary>The layout when both numbers are fixed; null when the source decides one of them.</summary>
    public WorkerLayout? Fixed => Workers is { } workers && CopiesPerWorker is { } copies ? new WorkerLayout(workers, copies) : null;

    /// <summary>The fixed numbers, and for the others the measured layout's.</summary>
    public WorkerLayout Fill(WorkerLayout measured) => new(Workers ?? measured.Workers, CopiesPerWorker ?? measured.CopiesPerWorker);
}
