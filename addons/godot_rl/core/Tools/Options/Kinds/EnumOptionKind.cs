using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using GodotRL.Config;
using GodotRL.Keys;

namespace GodotRL.Tools;

/// <summary>Any enum: one of its values, stored by its C# name.</summary>
public sealed class EnumOptionKind : ToolOptionKind
{
    public override string Id => "enum";
    public override string Label => "Choice";
    public override Type ValueType => typeof(Enum);
    public override ToolOptionControl Control => ToolOptionControl.Choice;

    internal override bool Takes(Type type) => type.IsEnum;

    internal override IReadOnlyList<ToolCandidate> CandidatesOf(ToolOptionContext context) =>
        [.. Enum.GetNames(EnumOf(context.Property)).Select(name => new ToolCandidate(name, KeyName.WordsOf(name)))];

    internal override JsonElement WriteValue(object value) => OptionJson.Of(value.ToString()!);

    internal override bool TryReadValue(JsonElement json, ToolOptionContext context, out object? value) =>
        SettingJson.TryReadEnum(json, EnumOf(context.Property), out value);

    internal override SettingFault? FaultOf(object value, PropertyInfo property) =>
        SettingRules.CheckEnum(SettingRules.LabelOf(property, property.GetCustomAttribute<OptionAttribute>(inherit: true)?.Label), EnumOf(property), value);

    static Type EnumOf(PropertyInfo property) => Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
}
