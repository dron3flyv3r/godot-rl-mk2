using System;
using GodotRL.Config;
using GodotRL.Diagnostics;

namespace GodotRL.Discovery;

/// <summary>A kind a slot can hold (an optimizer): the concrete config record, the slot's abstract record, and its traits.</summary>
public sealed class PartKind : ConfigKind
{
    internal PartKind(Type configType, Type slotType, PartTraits traits)
    {
        ConfigType = configType;
        SlotType = slotType;
        Traits = traits;
    }

    public override Type ConfigType { get; }
    /// <summary>The abstract record directly under <see cref="PartConfig"/> that this kind derives from (<c>OptimizerConfig</c>).</summary>
    public Type SlotType { get; }
    public PartTraits Traits { get; }
    public override Type FamilyType => SlotType;
    public override string Id => Traits.Id;
    public override string Label => Traits.Label;

    /// <summary>The catalog entry for a config's own type; stops with <see cref="PartCodes.UnlistedKind"/> when none has it.</summary>
    public static PartKind Of(PartConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        foreach (var kind in Catalog<PartKind>.All)
            if (kind.ConfigType == config.GetType()) return kind;
        throw DiagnosticException.Of(PartCodes.UnlistedKind, config.GetType().Name,
            $"{config.GetType().Name} is in no catalog, so a file cannot name it; declare it in an assembly marked [GodotRLExtension].");
    }
}
