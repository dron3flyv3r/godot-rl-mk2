using System.Collections.Generic;
using GodotRL.Observations;

namespace GodotRL.Tools.BuiltIn;

/// <summary>All that was explained since the tool opened, so an option set back shows at once.</summary>
sealed class Explanations(ModelNetwork model, Recording recording, EpisodeMemory memory)
{
    readonly Dictionary<(AttributionMethod Method, int Action, ObservationKey Input), ExplainedSteps> _known = [];

    public ExplainedSteps Of(AttributionMethod method, ActionRef action, ObservationKey input)
    {
        var key = (method, action.Index, input);
        if (!_known.TryGetValue(key, out var steps)) _known[key] = steps = new ExplainedSteps(method, ExplainedOutput.Of(model, action), input, recording, memory);
        return steps;
    }
}
