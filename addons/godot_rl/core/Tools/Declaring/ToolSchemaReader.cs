using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GodotRL.Config;
using GodotRL.Diagnostics;

namespace GodotRL.Tools;

/// <summary>Reads what a tool class declares: each property and method that carries an attribute, base class first.</summary>
internal sealed class ToolSchemaReader(IReadOnlyList<ToolInputKind> inputKinds, IReadOnlyList<ToolOptionKind> optionKinds)
{
    /// <summary>Private and static ones too: an attribute there is a mistake to report, not to pass over.</summary>
    const BindingFlags Anywhere = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

    public ToolSchema Read(Type type, DiagnosticList problems)
    {
        var inputs = new List<ToolInputEntry>();
        var options = new List<ToolOptionEntry>();
        foreach (var property in DeclaredProperties(type))
        {
            var at = problems.Under(property.Name);
            var input = property.GetCustomAttribute<InputAttribute>(inherit: true);
            var option = property.GetCustomAttribute<OptionAttribute>(inherit: true);
            if (ToolProperty.FaultOf(property, isBoth: input is not null && option is not null) is { } fault)
                at.Error(ToolDeclarationCodes.BadProperty, "", fault);
            else if (input is not null && InputOf(property, input, at) is { } inputEntry)
                inputs.Add(inputEntry);
            else if (option is not null && OptionOf(property, option, at) is { } optionEntry)
                options.Add(optionEntry);
        }
        return new ToolSchema(type, inputs, options, ToolActionReader.Read(type, problems));
    }

    static IEnumerable<PropertyInfo> DeclaredProperties(Type type) =>
        DeclaredMembers.PropertiesBaseFirst(type, Anywhere)
            .Where(p => p.IsDefined(typeof(InputAttribute), inherit: true) || p.IsDefined(typeof(OptionAttribute), inherit: true))
            .DistinctBy(p => p.Name, StringComparer.Ordinal);

    ToolInputEntry? InputOf(PropertyInfo property, InputAttribute attribute, DiagnosticList problems)
    {
        var type = property.PropertyType;
        var kind = InputKindOf(type);
        bool isList = kind is null && type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IReadOnlyList<>);
        if (isList) kind = InputKindOf(type.GetGenericArguments()[0]);
        if (kind is null)
        {
            problems.Error(ToolDeclarationCodes.NoInputKind, "", $"No input kind loads a {ToolProperty.NameOf(type)}.");
            return null;
        }
        if (attribute.StartsWith < 0 || (attribute.StartsWith > 0 && !isList))
            problems.Error(ToolDeclarationCodes.BadStart, "", isList ? $"StartsWith is {attribute.StartsWith}." : "The property takes one.");
        return new ToolInputEntry(property.Name, SettingRules.LabelOf(property, null), property, kind, ToolProperty.IsNullable(property), isList, attribute.Follow,
            property.GetCustomAttribute<InputFilterAttribute>(inherit: true), attribute.StartsWith);
    }

    ToolInputKind? InputKindOf(Type type) => inputKinds.FirstOrDefault(k => k.ValueType == type);

    ToolOptionEntry? OptionOf(PropertyInfo property, OptionAttribute attribute, DiagnosticList problems)
    {
        var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
        var kind = optionKinds.FirstOrDefault(k => k.ValueType == type) ?? optionKinds.FirstOrDefault(k => k.Takes(type));
        if (kind is null)
        {
            problems.Error(ToolDeclarationCodes.NoOptionKind, "", $"No option kind holds a {ToolProperty.NameOf(type)}.");
            return null;
        }
        if (!(attribute.Min <= attribute.Max))
            problems.Error(ToolDeclarationCodes.BadLimits, "", $"Min is {attribute.Min} and Max is {attribute.Max}.");
        if (kind.Control == ToolOptionControl.None && !attribute.Hidden)
            problems.Warn(ToolDeclarationCodes.NoControl, "", $"A {ToolProperty.NameOf(type)} has no control on the page.");
        if (attribute.Look == OptionLook.Buttons && kind.Control != ToolOptionControl.Choice)
            problems.Warn(ToolDeclarationCodes.NoButtons, "", $"A {ToolProperty.NameOf(type)} cannot be shown as buttons.");
        return new ToolOptionEntry(property.Name, SettingRules.LabelOf(property, attribute.Label), property, kind, ToolProperty.IsNullable(property), attribute);
    }
}
