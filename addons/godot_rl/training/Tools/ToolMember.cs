using System;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;

namespace GodotRL.Tools;

/// <summary>Which input, option or action of the tool an expression of an own view names (<c>t =&gt; t.Threshold</c>).</summary>
static class ToolMember
{
    public static ToolInputEntry? InputOf(ToolSchema schema, LambdaExpression expression) =>
        schema.Inputs.FirstOrDefault(input => input.Name == PropertyOf(expression));

    public static ToolOptionEntry OptionOf(ToolSchema schema, LambdaExpression expression) =>
        schema.Options.FirstOrDefault(option => option.Name == PropertyOf(expression))
        ?? throw new ArgumentException($"'{expression}' does not name an [Option] of {schema.ToolType.Name}.", nameof(expression));

    public static ToolActionEntry ActionOf(ToolSchema schema, LambdaExpression expression) =>
        schema.Actions.FirstOrDefault(action => action.Name == MethodOf(expression))
        ?? throw new ArgumentException($"'{expression}' does not name a [ToolAction] of {schema.ToolType.Name}, such as t => t.Export.", nameof(expression));

    static string? PropertyOf(LambdaExpression expression) =>
        WithoutConversion(expression.Body) is MemberExpression { Member: PropertyInfo property, Expression: ParameterExpression } ? property.Name : null;

    /// <summary>The compiler writes a method as a value as a call that makes a delegate of a constant <see cref="MethodInfo"/>.</summary>
    static string? MethodOf(LambdaExpression expression) =>
        WithoutConversion(expression.Body) is MethodCallExpression { Object: ConstantExpression { Value: MethodInfo method } } ? method.Name : null;

    static Expression WithoutConversion(Expression expression) =>
        expression is UnaryExpression { NodeType: ExpressionType.Convert } conversion ? WithoutConversion(conversion.Operand) : expression;
}
