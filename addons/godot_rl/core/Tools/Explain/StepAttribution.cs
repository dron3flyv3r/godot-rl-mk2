namespace GodotRL.Tools;

/// <summary>What each value of an input did at one step, and for which output: a step's own choice is set in it.</summary>
public sealed record StepAttribution(RecordedStep Step, ExplainedOutput Output, float[] Values);
