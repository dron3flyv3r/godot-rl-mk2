using System;
using System.Globalization;
using System.Linq.Expressions;

namespace GodotRL.Tools;

/// <summary>
/// The value of an expression such as <c>t =&gt; (int)t.Threshold</c>, once the property's own value is known. C# writes a conversion into
/// the expression by itself when a view asks for another type (<c>Get&lt;double&gt;</c> of a float).
/// </summary>
static class OptionCast
{
    public static object? Apply(LambdaExpression expression, object? value) => Of(expression.Body, value);

    static object? Of(Expression expression, object? value)
    {
        if (expression is not UnaryExpression { NodeType: ExpressionType.Convert } conversion) return value;
        object? inner = Of(conversion.Operand, value);
        return conversion.Method is { } method ? method.Invoke(null, [inner]) : To(conversion.Type, inner);
    }

    /// <summary>As a C# cast does it: a fraction is cut off.</summary>
    static object? To(Type type, object? value)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (value is null || type.IsInstanceOfType(value)) return value;
        if (type.IsEnum) return Enum.ToObject(type, value);
        if (value is float or double && type != typeof(float) && type != typeof(double)) value = Math.Truncate(Convert.ToDouble(value, CultureInfo.InvariantCulture));
        return Convert.ChangeType(value, type, CultureInfo.InvariantCulture);
    }
}
