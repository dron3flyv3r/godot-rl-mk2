using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace GodotRL.Config;

/// <summary>A class's members in the order people read them: the base class first, each class in declaration order.</summary>
internal static class DeclaredMembers
{
    /// <summary>A property declared again further down (an override) comes once per declaration.</summary>
    public static IEnumerable<PropertyInfo> PropertiesBaseFirst(Type type, BindingFlags flags) =>
        BaseFirst(type, t => t.GetProperties(flags | BindingFlags.DeclaredOnly));

    public static IEnumerable<MethodInfo> MethodsBaseFirst(Type type, BindingFlags flags) =>
        BaseFirst(type, t => t.GetMethods(flags | BindingFlags.DeclaredOnly));

    static IEnumerable<TMember> BaseFirst<TMember>(Type type, Func<Type, TMember[]> declaredBy) where TMember : MemberInfo
    {
        var chain = new Stack<Type>();
        for (var t = type; t is not null && t != typeof(object); t = t.BaseType) chain.Push(t);
        return chain.SelectMany(t => declaredBy(t).OrderBy(m => m.MetadataToken));
    }
}
