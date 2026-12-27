namespace GodotRL.Tools.BuiltIn;

/// <summary>The shares over the whole recording: they need each sampled step once, whether or not it is kept.</summary>
sealed class RecordingPart(ExplainedNumbers explained) : IExplainedPart
{
    public ExplainedSteps Explained => explained;

    public bool Knows(RecordedStep step) => explained.OverTheRecording.Has(step);
}
