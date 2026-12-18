namespace GodotRL.Distributed.Layout;

/// <summary>Seam: the layout a run uses. Null means none is known for <paramref name="key"/>: calibrate first.</summary>
public interface ILayoutSource
{
    WorkerLayout? Layout(LayoutKey key);
}
