namespace GodotRL.Data;

/// <summary>How the per-agent step floor of an on-policy update is set: asked of the algorithm, none, or a fixed count.</summary>
public enum StepFloorMode : byte { Auto, Off, Fixed }
