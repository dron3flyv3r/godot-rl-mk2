using System;
using System.Collections.Generic;
using GodotRL.Keys;
using GodotRL.Tensors;
using GodotRL.Seeding;

namespace GodotRL.NN;

public enum ForwardMode : byte { Acting, Updating }

/// <summary>Per-row values of policy settings (temperature and outside settings), [rows] each.</summary>
public sealed class SettingValues
{
    readonly Setting[] _settings;
    readonly Tensor?[] _values;

    public SettingValues(IReadOnlyList<Setting> settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _settings = new Setting[settings.Count];
        for (int i = 0; i < _settings.Length; i++) _settings[i] = settings[i];
        _values = new Tensor?[_settings.Length];
    }

    public IReadOnlyList<Setting> Settings => _settings;

    public Tensor this[Setting setting] =>
        _values[IndexOf(setting)] ?? throw new InvalidOperationException($"No values were set for the setting '{setting}'.");

    public bool Has(Setting setting) => Array.IndexOf(_settings, setting) >= 0;

    /// <summary>Sets the [rows] values of one setting for the next forward pass.</summary>
    public void Set(Setting setting, Tensor values) => _values[IndexOf(setting)] = values ?? throw new ArgumentNullException(nameof(values));

    int IndexOf(Setting setting)
    {
        int index = Array.IndexOf(_settings, setting);
        return index >= 0 ? index : throw new ArgumentException($"'{setting}' is not one of these settings.", nameof(setting));
    }
}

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
