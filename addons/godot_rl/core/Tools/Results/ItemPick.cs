using System;
using System.Linq.Expressions;

namespace GodotRL.Tools;

/// <summary>What a click on an item of a result does: the option it sets, and the value of each item.</summary>
sealed record ItemPick(string Option, object? Chosen, Func<int, object?> ValueOf)
{
    public static ItemPick Of<TValue>(Expression<Func<TValue>> option, Func<int, TValue> value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new ItemPick(OptionExpression.NameOf(option), OptionExpression.ValueOf(option), item => value(item));
    }
}
