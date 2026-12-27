using System.Collections.Generic;
using System.Linq;

namespace GodotRL.Tools.BuiltIn;

/// <summary>Which step a page is about.</summary>
static class ShownStep
{
    /// <summary>The step with these numbers; the first of the episode, or of the first episode, where there is none with them.</summary>
    /// <param name="episodes">At least one.</param>
    public static RecordedStep Find(IReadOnlyList<RecordedEpisode> episodes, int episode, int step)
    {
        var found = episodes.FirstOrDefault(e => e.Number == episode) ?? episodes[0];
        return found.Steps[step >= 1 && step <= found.Steps.Count ? step - 1 : 0];
    }
}
