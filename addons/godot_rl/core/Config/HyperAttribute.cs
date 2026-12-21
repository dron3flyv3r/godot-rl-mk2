using System;

namespace GodotRL.Config;

/// <summary>
/// A tunable setting of a config record or layer settings: shown in the Inspector (through the generated
/// <c>RL…Config</c> resource), saved in run configs, and searchable. Limits are checked when the config is read.
/// A nullable property is optional: null means the feature is off (the Inspector shows a toggle and the value).
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field)]
public sealed class HyperAttribute : Attribute
{
    public double Min { get; set; } = double.NegativeInfinity;
    public double Max { get; set; } = double.PositiveInfinity;
    /// <summary>The slider's end; values above are allowed.</summary>
    public double SoftMax { get; set; } = double.PositiveInfinity;
    public bool Log { get; set; }
    public string? Label { get; set; }
    public string? Help { get; set; }
    public string? Group { get; set; }
    /// <summary>Changeable while training through a <c>Knob</c> declared over this property.</summary>
    public bool Live { get; set; }
    /// <summary>
    /// Shown in a run's summary (run.json, the Runs page's details): a value setting as its label and value, a slot as
    /// the kind it holds. Mark the few settings that tell runs apart.
    /// </summary>
    public bool Summary { get; set; }
}

/// <summary>A config property set only from code (delegates, objects): no Inspector field, not in run configs.</summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field)]
public sealed class CodeOnlyAttribute : Attribute;
