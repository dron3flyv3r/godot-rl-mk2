using System;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using GodotRL.Config;

namespace GodotRL.Tools;

/// <summary>A number inside the limits of its <see cref="OptionAttribute"/>.</summary>
public abstract class NumberOptionKind<T> : ToolOptionKind<T> where T : struct, IConvertible
{
    public sealed override ToolOptionControl Control => ToolOptionControl.Number;

    protected abstract bool TryParse(JsonElement json, out T value);

    /// <summary>A number outside the limits is refused too.</summary>
    public sealed override bool TryRead(JsonElement json, ToolOptionContext context, out T value)
    {
        ArgumentNullException.ThrowIfNull(context);
        return TryParse(json, out value) && FaultOf(value, context.Property) is null;
    }

    internal sealed override SettingFault? FaultOf(JsonElement json, PropertyInfo property) =>
        TryParse(json, out var value) ? FaultOf(value, property)
        : SettingJson.TryRead(json, out double number) && !double.IsInteger(number)
            ? new($"{SettingRules.LabelOf(property, AttributeOf(property).Label)} must be a {Label.ToLowerInvariant()}, not {json.GetRawText()}.")
        : null;

    static OptionAttribute AttributeOf(PropertyInfo property) => property.GetCustomAttribute<OptionAttribute>(inherit: true) ?? new OptionAttribute();

    static SettingFault? FaultOf(T value, PropertyInfo property)
    {
        var option = AttributeOf(property);
        return SettingRules.CheckNumber(SettingRules.LabelOf(property, option.Label),
            Convert.ToDouble(value, CultureInfo.InvariantCulture), option.Min, option.Max);
    }
}
