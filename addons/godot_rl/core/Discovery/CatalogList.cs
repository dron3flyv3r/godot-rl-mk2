using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace GodotRL.Discovery;

/// <summary>A <see cref="GdCatalogListAttribute"/> view: its const name and ids.</summary>
public sealed record CatalogList(string ConstName, IReadOnlyList<string> Ids)
{
    /// <summary>The list a marked method declares.</summary>
    public static CatalogList Of(Func<IEnumerable<string>> list) => Of(list.Method);

    internal static CatalogList Of(MethodInfo method)
    {
        var attribute = method.GetCustomAttribute<GdCatalogListAttribute>()
            ?? throw new ArgumentException($"{method.DeclaringType?.Name}.{method.Name} is not marked [GdCatalogList].", nameof(method));
        if (!method.IsStatic || !method.IsPublic || method.GetParameters().Length != 0 || !typeof(IEnumerable<string>).IsAssignableFrom(method.ReturnType))
            throw new ArgumentException($"[GdCatalogList] {method.DeclaringType?.Name}.{method.Name} must be public static, take nothing and return IEnumerable<string>.", nameof(method));
        return new CatalogList(attribute.ConstName, ((IEnumerable<string>)method.Invoke(null, null)!).ToArray());
    }
}
