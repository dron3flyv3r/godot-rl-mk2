using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Reflection;
using Godot;
using GodotRL.Config;

namespace GodotRL;

/// <summary>
/// <see cref="ShownWhenAttribute"/> on a hand-written node or resource (a generated config leaf emits its own rule): its
/// <c>_ValidateProperty</c> calls <see cref="Apply"/> (every <c>RLAcademyModule</c> does in its base), which hides each export while the setting it is shown for holds
/// another value, and the setting's setter calls <see cref="ConfigLeaves.RefreshInspector"/>. The rules of a type are read
/// once, by reflection, and kept; an attribute that names no bool or enum property of the type, or a value of another type,
/// throws at that first read.
/// </summary>
public static class ShownWhenRules
{
    static readonly ConcurrentDictionary<Type, Rule[]> ByType = new();

    public static void Apply(GodotObject owner, Godot.Collections.Dictionary property)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(property);
        var rules = ByType.GetOrAdd(owner.GetType(), RulesOf);
        if (rules.Length == 0) return;
        var name = property["name"].AsStringName();
        foreach (var rule in rules)
            if (rule.Shown == name && !Equals(rule.Setting.GetValue(owner), rule.Value)) ConfigLeaves.HideInInspector(property);
    }

    static Rule[] RulesOf(Type type)
    {
        var rules = new List<Rule>();
        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (property.GetCustomAttribute<ShownWhenAttribute>() is not { } shown) continue;
            var setting = type.GetProperty(shown.Setting, BindingFlags.Public | BindingFlags.Instance);
            if (setting is null || !(setting.PropertyType == typeof(bool) || setting.PropertyType.IsEnum))
                throw new InvalidOperationException($"{type.Name}.{property.Name}: [ShownWhen] names '{shown.Setting}', which is not a bool or enum property of {type.Name}.");
            if (shown.Value?.GetType() != setting.PropertyType)
                throw new InvalidOperationException($"{type.Name}.{property.Name}: [ShownWhen] value {shown.Value} is not a {setting.PropertyType.Name}.");
            rules.Add(new Rule(new StringName(property.Name), setting, shown.Value));
        }
        return [.. rules];
    }

    sealed record Rule(StringName Shown, PropertyInfo Setting, object Value);
}
