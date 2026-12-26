using System;
using System.Collections.Generic;
using System.Reflection;
using GodotRL.Config;
using GodotRL.Diagnostics;

namespace GodotRL.Discovery;

/// <summary>Reads concrete <see cref="PartConfig"/> records with a static <c>Traits</c> field into kinds.</summary>
public sealed class PartSource : DescriptorSource<PartKind>
{
    public override Type Marker => typeof(PartConfig);

    public static readonly DiagnosticCode MissingTraits = new("catalog.part_traits", Severity.Error,
        "A config part has no 'public static readonly PartTraits Traits' field.",
        "Add the Traits field (in code that extends GodotRL).");
    public static readonly DiagnosticCode MissingConstructor = new("catalog.part_constructor", Severity.Error,
        "A config part has no public parameterless constructor.",
        "Add one; it gives the part's defaults (in code that extends GodotRL).");

    public override IEnumerable<PartKind> From(Type type, DiagnosticList problems)
    {
        if (type.IsAbstract || type.IsGenericTypeDefinition || !typeof(PartConfig).IsAssignableFrom(type)) yield break;
        var name = type.FullName ?? type.Name;
        var field = type.GetField("Traits", BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly);
        if (field is null || !field.IsInitOnly || field.FieldType != typeof(PartTraits) || field.GetValue(null) is not PartTraits traits)
        {
            problems.Error(MissingTraits, name, "A config kind needs 'public static readonly PartTraits Traits'.");
            yield break;
        }
        if (type.GetConstructor(Type.EmptyTypes) is null)
        {
            problems.Error(MissingConstructor, name, "A config kind needs a public parameterless constructor (its defaults).");
            yield break;
        }
        yield return new PartKind(type, SlotOf(type), traits);
    }

    static Type SlotOf(Type type)
    {
        var slot = type;
        while (slot.BaseType != typeof(PartConfig)) slot = slot.BaseType!;
        return slot;
    }
}
