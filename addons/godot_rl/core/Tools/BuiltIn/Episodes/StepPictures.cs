using System.Collections.Generic;
using System.Linq;
using GodotRL.Observations;

namespace GodotRL.Tools.BuiltIn;

/// <summary>What one picture input of the agent showed at the steps of a recording. The pictures of the last episode asked for are kept.</summary>
sealed class StepPictures(Recording recording, ObservationKey input)
{
    readonly Dictionary<RecordedStep, Picture> _known = [];

    public ObservationKey Input => input;

    public Picture Of(RecordedStep step)
    {
        if (_known.TryGetValue(step, out var known)) return known;
        if (_known.Count > 0 && _known.Keys.First().Episode != step.Episode) _known.Clear();
        var shape = recording.Observations.ShapeOf(input);
        return _known[step] = Picture.Colors(shape[0], shape[1], recording.Values(step, input));
    }

    public static string LabelOf(RecordedStep step) => $"Step {step.Number}";
}
