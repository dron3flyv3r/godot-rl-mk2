using GodotRL.Distributed.Layout;

namespace GodotRL.MultiProcess;

/// <summary>
/// What the node's Workers and Copies Per Worker settings (or the Train menu's pick for one launch) say about the layout:
/// each number fixed, or left to the layout source (calibration). Two fixed numbers need no source at all.
/// <see cref="CopiesFromScene"/> marks a copies count the scene implies rather than the user set: a scene without
/// <c>RLArenaCopies</c> always runs one copy, which is no choice of the user's, so it neither makes the layout partly
/// fixed nor holds calibration to a fixed number.
/// </summary>
public readonly record struct LayoutChoices(int? Workers, int? CopiesPerWorker, bool CopiesFromScene = false)
{
    public bool AllFixed => Workers is not null && CopiesPerWorker is not null;

    /// <summary>The layout when both numbers are fixed; null when the source decides one of them.</summary>
    public WorkerLayout? Fixed => Workers is { } workers && CopiesPerWorker is { } copies ? new WorkerLayout(workers, copies) : null;

    /// <summary>The copies count the user set; null when it is Auto or only implied by the scene.</summary>
    public int? SetCopies => CopiesFromScene ? null : CopiesPerWorker;

    /// <summary>The user set at least one of the numbers.</summary>
    public bool AnySet => Workers is not null || SetCopies is not null;

    /// <summary>The fixed numbers, and for the others the measured layout's.</summary>
    public WorkerLayout Fill(WorkerLayout measured) => new(Workers ?? measured.Workers, CopiesPerWorker ?? measured.CopiesPerWorker);
}
