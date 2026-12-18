using GodotRL.Diagnostics;
using GodotRL.Distributed.Layout;

namespace GodotRL.Training.MultiProcess;

/// <summary>
/// What the node's Workers and Copies Per Worker settings say about the layout: each number fixed, or left to the layout
/// source (calibration). Two fixed numbers need no source at all.
/// </summary>
public readonly record struct LayoutChoices(int? Workers, int? CopiesPerWorker)
{
    public bool AllFixed => Workers is not null && CopiesPerWorker is not null;

    public LayoutOrigin Origin => AllFixed ? LayoutOrigin.Fixed : LayoutOrigin.Auto;

    /// <summary>
    /// The layout: the fixed numbers, and for the others the source's. A source with no answer leaves them at 1, with a
    /// warning (<see cref="MultiProcessCodes.NoLayout"/>).
    /// </summary>
    public WorkerLayout Resolve(ILayoutSource source, LayoutKey key, DiagnosticList diagnostics)
    {
        if (Workers is { } workers && CopiesPerWorker is { } copies) return new WorkerLayout(workers, copies);
        var measured = source.Layout(key);
        if (measured is null) diagnostics.Warn(MultiProcessCodes.NoLayout, "", "The Auto layout was not measured; one worker with one copy runs.");
        return new WorkerLayout(Workers ?? measured?.Workers ?? 1, CopiesPerWorker ?? measured?.CopiesPerWorker ?? 1);
    }
}
