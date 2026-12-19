namespace GodotRL.Distributed.Layout;

/// <summary>
/// Seam: the layout a run uses. The learner asks once per tick until it gets one, so a source may take its time (a
/// calibration measures first): null means not known yet. <see cref="Origin"/> says where the answer came from.
/// </summary>
public interface ILayoutSource
{
    WorkerLayout? Layout(LayoutRequest request);

    /// <summary>Where this source's layouts come from: <see cref="LayoutOrigin.Auto"/> unless it keeps numbers set by hand.</summary>
    LayoutOrigin Origin => LayoutOrigin.Auto;
}
