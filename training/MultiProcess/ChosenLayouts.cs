using System;
using GodotRL.Distributed.Layout;

namespace GodotRL.MultiProcess;

/// <summary>
/// A layout source that keeps the numbers the node fixed and takes the others from the Auto source (calibration); its
/// layouts are <see cref="LayoutOrigin.Mixed"/> when it kept one. Disposing it disposes the Auto source.
/// </summary>
public sealed class ChosenLayouts(LayoutChoices choices, ILayoutSource auto) : ILayoutSource, IDisposable
{
    public void Dispose() => (auto as IDisposable)?.Dispose();

    public WorkerLayout? Layout(LayoutRequest request) => auto.Layout(request) is { } measured ? choices.Fill(measured) : null;

    public LayoutOrigin Origin => choices.Workers is null && choices.CopiesPerWorker is null ? auto.Origin : LayoutOrigin.Mixed;
}
