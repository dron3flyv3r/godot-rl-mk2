using GodotRL.Policies;
using GodotRL.Seeding;

namespace GodotRL.NN;

public enum ForwardMode : byte { Acting, Updating }

/// <summary>Per-call context: train/eval is a property of the call, never a flag on the module tree.</summary>
public readonly struct ForwardContext
{
    public ForwardMode Mode { get; init; }
    /// <summary>Per-row policy setting values (temperature, outside settings); null when none.</summary>
    public SettingValues? Settings { get; init; }
    /// <summary>The step's rng, for dropout and noise.</summary>
    public Rng? Rng { get; init; }

    public static ForwardContext Acting => default;
    public static ForwardContext Updating(Rng? rng = null) => new() { Mode = ForwardMode.Updating, Rng = rng };
}
