namespace GodotRL.Distributed.Layout;

/// <summary>
/// Seam: the layout a run uses. The learner asks once per tick until it gets one, so a source may take its time (a
/// calibration measures first): null means not known yet.
/// </summary>
public interface ILayoutSource
{
    WorkerLayout? Layout(LayoutRequest request);
}
