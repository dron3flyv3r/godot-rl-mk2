using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using GodotRL.Codegen;
using GodotRL.Keys;

namespace GodotRL.Discovery;

/// <summary>
/// Every <see cref="GdMirrorAttribute"/> section of the scanned assemblies, found by reflection when a parity test
/// or golden asks (never at run time). An enum gives its members (GDScript spelling, int values); a class gives its
/// public static fields (StringName, string, key, int or bool, as text) and its public nested types as sections of
/// their own. A class without static fields is only a container.
/// </summary>
public static class Mirrors
{
    public static IReadOnlyList<MirrorSection> All => From(Catalog.ExtensionTypes(exportedOnly: false));

    public static IReadOnlyList<MirrorSection> From(IEnumerable<Type> types)
    {
        var sections = new List<MirrorSection>();
        foreach (var type in types.OrderBy(t => t.FullName, StringComparer.Ordinal))
        {
            if (type.GetCustomAttribute<GdMirrorAttribute>() is not { } mirror) continue;
            string member = mirror.Member ?? type.Name;
            if (type.IsEnum || StaticFields(type).Any()) sections.Add(SectionOf(type, mirror.Script, member));
            if (type.IsEnum) continue;
            foreach (var nested in type.GetNestedTypes(BindingFlags.Public).OrderBy(t => t.MetadataToken))
                if (!nested.IsDefined(typeof(GdMirrorAttribute), inherit: false))
                    sections.Add(SectionOf(nested, mirror.Script, nested.Name));
        }
        return sections.OrderBy(s => s.CsType.FullName, StringComparer.Ordinal).ToArray();
    }

    static MirrorSection SectionOf(Type type, string script, string member)
    {
        var names = type.IsEnum
            ? Enum.GetNames(type).Select(n => (GdText.Upper(n), Convert.ToInt64(Enum.Parse(type, n), CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture)))
            : StaticFields(type).Select(f => (GdText.Upper(f.Name), TextOf(f.GetValue(null))));
        return new MirrorSection(type, script, member, names.ToArray());
    }

    static IEnumerable<FieldInfo> StaticFields(Type type) =>
        type.GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly).OrderBy(f => f.MetadataToken);

    static string TextOf(object? value) => value switch
    {
        null => "",
        Key key => key.Name,
        bool b => b ? "true" : "false",
        IFormattable number => number.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? "",
    };
}
