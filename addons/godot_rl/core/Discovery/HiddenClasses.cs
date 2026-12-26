using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.Diagnostics;

namespace GodotRL.Discovery;

/// <summary>
/// Reports the classes a catalog leaves out only because they are not public: a class that carries a source's
/// <see cref="DescriptorSource{T}.Marker"/> attribute, and one that derives from a source's marker or that the catalog would create itself
/// (a descriptor or a source with a public constructor without parameters, which a hidden class has when it writes none).
/// Hidden on purpose, so not reported: an abstract or generic class, one whose instance a public field already gives, and one inside a
/// private nested class. An attribute says what the author wants, so there a private nested class is reported too.
/// </summary>
sealed class HiddenClasses(Type descriptor, Type source, IReadOnlySet<Type> known, IReadOnlyList<Type> markers)
{
    public void Report(IEnumerable<Type> types, DiagnosticList problems)
    {
        foreach (var type in types.Where(type => !type.IsVisible).OrderBy(NameOf, StringComparer.Ordinal))
            if (WantedAs(type) is { } what)
                problems.Error(CatalogCodes.NotPublic, NameOf(type), $"{type.Name} {what} but is not public; it is left out.");
    }

    string? WantedAs(Type type)
    {
        foreach (var marker in markers)
            if (IsAttribute(marker) && type.IsDefined(marker, inherit: false)) return $"has [{marker.Name.Replace("Attribute", "")}]";
        if (type.IsAbstract || type.IsGenericTypeDefinition || IsPrivate(type)) return null;
        var made = markers.FirstOrDefault(marker => marker.IsAssignableFrom(type)) ?? CreatedBase(type);
        return made is null ? null : $"derives from {PlainNameOf(made)}";
    }

    /// <summary>The base the catalog itself would create the class for.</summary>
    Type? CreatedBase(Type type) =>
        type.GetConstructor(Type.EmptyTypes) is null || known.Contains(type) ? null
        : descriptor.IsAssignableFrom(type) ? descriptor
        : source.IsAssignableFrom(type) ? source
        : null;

    static bool IsAttribute(Type marker) => marker.IsSubclassOf(typeof(Attribute));

    static bool IsPrivate(Type type)
    {
        for (var at = type; at is not null; at = at.DeclaringType)
            if (at.IsNestedPrivate) return true;
        return false;
    }

    static string NameOf(Type type) => type.FullName ?? type.Name;
    static string PlainNameOf(Type type) => type.Name.Split('`')[0];
}
