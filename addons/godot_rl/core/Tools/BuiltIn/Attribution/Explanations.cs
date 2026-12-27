using System.Collections.Generic;
using System.Linq;
using GodotRL.Observations;

namespace GodotRL.Tools.BuiltIn;

/// <summary>All that was explained since the tool opened, so an option set back shows at once.</summary>
sealed class Explanations(ModelNetwork model, Recording recording, EpisodeMemory memory, StepStore store)
{
    readonly Dictionary<(AttributionMethod Method, int Action, ObservationKey Input), ExplainedPicture> _pictures = [];
    readonly Dictionary<(AttributionMethod Method, int Action), ExplainedNumbers> _numbers = [];

    public ExplainedPicture Of(AttributionMethod method, ActionRef action, StepPictures pictures)
    {
        var key = (method, action.Index, pictures.Input);
        if (!_pictures.TryGetValue(key, out var steps))
            _pictures[key] = steps = new ExplainedPicture(method, ExplainedOutput.Of(model, action), pictures, recording, memory, store);
        return steps;
    }

    public ExplainedNumbers Of(AttributionMethod method, ActionRef action, ModelNumbers numbers)
    {
        var key = (method, action.Index);
        if (!_numbers.TryGetValue(key, out var steps))
            _numbers[key] = steps = new ExplainedNumbers(method, ExplainedOutput.Of(model, action), numbers,
                [.. recording.Observations.Inputs.Where(ObservationKinds.IsPicture)], recording, memory, store);
        return steps;
    }
}
