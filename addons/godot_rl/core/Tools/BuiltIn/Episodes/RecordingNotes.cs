using System.Collections.Generic;

namespace GodotRL.Tools.BuiltIn;

/// <summary>What a reader must know about the recording and the model to not misread the page: one short line each.</summary>
static class RecordingNotes
{
    public static IEnumerable<Text> Of(ModelNetwork model, Recording recording)
    {
        if (!recording.IsOf(model))
            yield return new Text(recording.Source is { } source
                ? $"This recording was made with another model ({source.ModelFile}). The page explains what the chosen model would do."
                : "No model played in this recording. The page explains what the chosen model would do.", TextTone.Warning);
        if (model.Network.StateSize > 0) yield return new Text("This model has a memory. What it remembered is held fixed.");
    }

    /// <summary>Whether the two can be used together: a run's models may read something else than the recorded agents saw.</summary>
    public static Availability Check(ModelNetwork model, Recording recording) =>
        recording.Fits(model) ? Availability.Ready : Availability.No("The agents of this recording see or do something else than this model.");
}
