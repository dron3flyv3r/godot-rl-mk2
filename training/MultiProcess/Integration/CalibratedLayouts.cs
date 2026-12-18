using System;
using GodotRL.Distributed.Layout;

namespace GodotRL.Training.MultiProcess.Integration;

/// <summary>
/// INTEGRATION POINT (stage 3): the layout source Auto uses, the calibrating one (cache first, measure when stale), built in
/// <c>Calibration/</c>. It answers for every <see cref="LayoutKey"/> it is asked, so a null from it means no layout could be found.
/// </summary>
internal static class CalibratedLayouts
{
    /// <summary>The source for a run of <paramref name="scene"/>; <paramref name="allowLargerUpdates"/> is the node's setting of that name.</summary>
    public static ILayoutSource For(string scene, bool allowLargerUpdates) =>
        throw new NotImplementedException("Stage 3: return the calibrating ILayoutSource of the Calibration folder.");
}
