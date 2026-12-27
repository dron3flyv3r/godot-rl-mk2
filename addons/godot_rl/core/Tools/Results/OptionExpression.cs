using System;
using System.Linq.Expressions;
using System.Reflection;

namespace GodotRL.Tools;

/// <summary>Reads which option <c>() =&gt; Layer</c> names, written inside the tool.</summary>
internal static class OptionExpression
{
    public static string NameOf<TValue>(Expression<Func<TValue>> option)
    {
        ArgumentNullException.ThrowIfNull(option);
        if (option.Body is not MemberExpression { Member: PropertyInfo property, Expression: { } owner } || !IsTool(owner))
            throw new ArgumentException(
                $"'{option}' does not name an option: write a property of the tool alone, such as () => Layer, and give values of exactly its type.", nameof(option));
        if (!property.IsDefined(typeof(OptionAttribute), inherit: true))
            throw new ArgumentException($"{property.Name} is not an option: mark the property [Option] so a click can set it.", nameof(option));
        return property.Name;
    }

    /// <summary>What the option is set to now.</summary>
    public static object? ValueOf<TValue>(Expression<Func<TValue>> option) => Read(option.Body);

    static object? Read(Expression? e) => e switch
    {
        ConstantExpression constant => constant.Value,
        MemberExpression { Member: FieldInfo field } member => field.GetValue(Read(member.Expression)),
        MemberExpression { Member: PropertyInfo property } member => property.GetValue(Read(member.Expression)),
        _ => null,
    };

    /// <summary>The tool itself, or a variable the compiler keeps it in (an async method, a lambda that also uses locals).</summary>
    static bool IsTool(Expression owner) => typeof(RLTool).IsAssignableFrom(owner.Type) && IsVariable(owner);

    static bool IsVariable(Expression e) =>
        e is ConstantExpression || (e is MemberExpression { Member: FieldInfo, Expression: { } outer } && IsVariable(outer));
}
