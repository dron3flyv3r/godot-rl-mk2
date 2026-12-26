using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using GodotRL.Diagnostics;

namespace GodotRL.Discovery;

/// <summary>What every catalog and the key index share: which assemblies are scanned and what is built-in.</summary>
public static class Catalog
{
    static readonly ConditionalWeakTable<Assembly, FrozenSet<string>> PluginNamespacesByAssembly = new();

    /// <summary>
    /// Declared by the core assembly, or in a namespace of the plugin's own Godot-side code (the plugin compiles into
    /// the game's assembly, so the assembly alone cannot tell): one with a <see cref="PluginNamespaceAttribute"/>
    /// type in the same assembly. Outside code in another <c>GodotRL.*</c> namespace is not built-in and needs a
    /// dotted id.
    /// </summary>
    public static bool IsBuiltinType(Type declaredBy) =>
        declaredBy.Assembly == typeof(Descriptor).Assembly || PluginNamespacesOf(declaredBy.Assembly).Contains(declaredBy.Namespace ?? "");

    /// <summary>
    /// The namespaces <paramref name="assembly"/> marks with <see cref="PluginNamespaceAttribute"/>; reflection runs
    /// once per assembly, at the first catalog or key index build that asks.
    /// </summary>
    public static IReadOnlySet<string> PluginNamespacesOf(Assembly assembly) =>
        PluginNamespacesByAssembly.GetValue(assembly, static a => TypesOf(a)
            .Where(t => t.IsDefined(typeof(PluginNamespaceAttribute), inherit: false) && IsPluginNamespaceName(t.Namespace))
            .Select(t => t.Namespace!)
            .ToFrozenSet(StringComparer.Ordinal));

    static bool IsPluginNamespaceName(string? ns) =>
        ns is not null && (ns == "GodotRL" || ns.StartsWith("GodotRL.", StringComparison.Ordinal));

    static Type[] TypesOf(Assembly assembly, bool exportedOnly = false)
    {
        try { return exportedOnly ? assembly.GetExportedTypes() : assembly.GetTypes(); }
        catch (ReflectionTypeLoadException e) { return e.Types.Where(t => t is not null).ToArray()!; }
    }

    /// <summary>The types of every loaded assembly marked <c>[assembly: GodotRLExtension]</c>, in a stable order.</summary>
    internal static IEnumerable<Type> ExtensionTypes(bool exportedOnly)
    {
        foreach (var assembly in ExtensionAssemblies())
        {
            foreach (var t in TypesOf(assembly, exportedOnly)) yield return t;
        }
    }

    /// <summary>
    /// <c>Catalog&lt;T&gt;.All</c> for a descriptor base known only as a type (catalog codegen; reflection, never per
    /// tick).
    /// </summary>
    public static IReadOnlyList<Descriptor> ItemsOf(Type kind) =>
        ((System.Collections.IEnumerable)CatalogOf(kind).GetProperty(nameof(Catalog<Descriptor>.All))!.GetValue(null)!).Cast<Descriptor>().ToArray();

    /// <summary>A private catalog of <paramref name="kind"/> built from explicit types (tests).</summary>
    internal static IReadOnlyList<Descriptor> ItemsOf(Type kind, IEnumerable<Type> types)
    {
        var build = CatalogOf(kind).GetMethod(nameof(Catalog<Descriptor>.BuildFrom), BindingFlags.NonPublic | BindingFlags.Static)!;
        var built = (ITuple)build.Invoke(null, [types])!;
        return ((System.Collections.IEnumerable)built[0]!).Cast<Descriptor>().ToArray();
    }

    static Type CatalogOf(Type kind) =>
        typeof(Descriptor).IsAssignableFrom(kind)
            ? typeof(Catalog<>).MakeGenericType(kind)
            : throw new ArgumentException($"{kind.Name} is not a Descriptor.", nameof(kind));

    static IEnumerable<Assembly> ExtensionAssemblies() =>
        AppDomain.CurrentDomain.GetAssemblies()
            .Where(a => !a.IsDynamic && a.IsDefined(typeof(GodotRLExtensionAttribute)))
            .OrderBy(a => a.FullName, StringComparer.Ordinal);
}

/// <summary>
/// Every descriptor of kind <typeparamref name="T"/> in assemblies marked <c>[assembly: GodotRLExtension]</c>,
/// found once (static readonly instances, parameterless classes, <see cref="DescriptorSource{T}"/>s) in a
/// deterministic order: built-ins first, then by id. No manual registration.
/// </summary>
public static class Catalog<T> where T : Descriptor
{
    static readonly ExtensionCache<Snapshot> Cache = new(() => Build(Catalog.ExtensionTypes(exportedOnly: true), Catalog.ExtensionTypes(exportedOnly: false)));

    public static ImmutableArray<T> All => Current.Items;

    /// <summary>Everything the last build found wrong.</summary>
    public static DiagnosticList Problems => Current.Problems;

    /// <summary>File and wire boundaries only: game and plugin code reach descriptors through their types.</summary>
    public static T Get(string id) =>
        TryGet(id, out var found) ? found
        : throw DiagnosticException.Of(CatalogCodes.UnknownId, id,
            $"No {typeof(T).Name} with id '{id}'. Known: {string.Join(", ", All.Select(d => d.Id))}.");

    public static bool TryGet(string id, [NotNullWhen(true)] out T? found) => Current.ById.TryGetValue(id, out found);

    /// <summary>The one descriptor whose class is <typeparamref name="TKind"/>.</summary>
    public static TKind Of<TKind>() where TKind : T
    {
        foreach (var d in All)
            if (d.GetType() == typeof(TKind)) return (TKind)(Descriptor)d;
        throw DiagnosticException.Of(CatalogCodes.UnknownId, typeof(TKind).Name,
            $"{typeof(TKind).Name} is not in the {typeof(T).Name} catalog.");
    }

    /// <summary>A private catalog from explicit types (tests that need broken or conflicting descriptors).</summary>
    internal static (ImmutableArray<T> Items, DiagnosticList Problems) BuildFrom(IEnumerable<Type> types)
    {
        var s = Build(types, types);
        return (s.Items, s.Problems);
    }

    static Snapshot Current => Cache.Value;

    /// <param name="allTypes">Hidden ones too; read only for a source with a <see cref="DescriptorSource{T}.Marker"/>.</param>
    static Snapshot Build(IEnumerable<Type> typeList, IEnumerable<Type> allTypes)
    {
        var problems = new DiagnosticList();
        var types = typeList.Where(t => t.IsVisible).OrderBy(t => t.FullName, StringComparer.Ordinal).ToList();
        var found = new List<(T Descriptor, Type DeclaredBy, string Place)>();
        var instanceClasses = new HashSet<Type>();

        foreach (var type in types)
            foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
            {
                if (!field.IsInitOnly || !typeof(T).IsAssignableFrom(field.FieldType)) continue;
                string place = $"{type.FullName}.{field.Name}";
                object? value;
                try { value = field.GetValue(null); }
                catch (Exception e)
                {
                    problems.Error(CatalogCodes.CreateFailed, place, Inner(e).Message);
                    continue;
                }
                if (value is not T d) continue;
                found.Add((d, type, place));
                instanceClasses.Add(d.GetType());
            }

        foreach (var type in types)
        {
            if (type.IsAbstract || type.IsGenericTypeDefinition || !typeof(T).IsAssignableFrom(type)) continue;
            if (instanceClasses.Contains(type) || type.GetConstructor(Type.EmptyTypes) is null) continue;
            try { found.Add(((T)Activator.CreateInstance(type)!, type, NameOf(type))); }
            catch (Exception e) { problems.Error(CatalogCodes.CreateFailed, NameOf(type), Inner(e).Message); }
        }

        foreach (var sourceType in types)
        {
            if (sourceType.IsAbstract || sourceType.IsGenericTypeDefinition || !typeof(DescriptorSource<T>).IsAssignableFrom(sourceType)) continue;
            DescriptorSource<T> source;
            try { source = (DescriptorSource<T>)Activator.CreateInstance(sourceType)!; }
            catch (Exception e)
            {
                problems.Error(CatalogCodes.CreateFailed, NameOf(sourceType), Inner(e).Message);
                continue;
            }
            foreach (var type in types)
            {
                try
                {
                    foreach (var d in source.From(type, problems)) found.Add((d, type, NameOf(type)));
                }
                catch (Exception e) { problems.Error(CatalogCodes.CreateFailed, NameOf(type), Inner(e).Message); }
            }
            if (source.Marker is { } marker) ReportHidden(marker, allTypes, problems);
        }

        var accepted = new List<(T Descriptor, string Place)>();
        foreach (var (d, declaredBy, place) in found)
        {
            d.IsBuiltin = Catalog.IsBuiltinType(declaredBy);
            if (!IdIsValid(d.Id, d.IsBuiltin, out string why))
            {
                problems.Error(CatalogCodes.BadId, NameOf(declaredBy), $"Id '{d.Id}' {why}; it is left out.");
                continue;
            }
            accepted.Add((d, place));
        }

        var duplicates = accepted.GroupBy(a => a.Descriptor.Id, StringComparer.Ordinal).Where(g => g.Count() > 1).ToList();
        foreach (var g in duplicates)
            problems.Error(CatalogCodes.DuplicateId, g.Key,
                $"Id '{g.Key}' is declared by {string.Join(" and ", g.Select(a => a.Place))}; both are left out.");
        var duplicateIds = duplicates.Select(g => g.Key).ToHashSet(StringComparer.Ordinal);

        var items = accepted.Select(a => a.Descriptor).Where(d => !duplicateIds.Contains(d.Id))
            .OrderBy(d => d.IsBuiltin ? 0 : 1).ThenBy(d => d.Id, StringComparer.Ordinal)
            .ToImmutableArray();
        return new Snapshot(items, items.ToFrozenDictionary(d => d.Id, StringComparer.Ordinal), problems);
    }

    static void ReportHidden(Type marker, IEnumerable<Type> types, DiagnosticList problems)
    {
        foreach (var type in types.Where(t => !t.IsVisible && t.IsDefined(marker, inherit: false)).OrderBy(NameOf, StringComparer.Ordinal))
            problems.Error(CatalogCodes.NotPublic, NameOf(type), $"{type.Name} has [{marker.Name.Replace("Attribute", "")}] but is not public; it is left out.");
    }

    static string NameOf(Type type) => type.FullName ?? type.Name;

    static bool IdIsValid(string id, bool builtin, out string why)
    {
        why = "";
        if (string.IsNullOrEmpty(id)) { why = "is empty"; return false; }
        int dot = id.IndexOf('.');
        if (builtin && dot >= 0) { why = "is a built-in id with a dot"; return false; }
        if (!builtin && dot < 0) { why = "needs a dotted owner (lab.my_kind) outside GodotRL"; return false; }
        foreach (char c in id)
            if (!(c is >= 'a' and <= 'z' || c is >= '0' and <= '9' || c is '_' or '.'))
            {
                why = "is not lowercase snake_case";
                return false;
            }
        return true;
    }

    static Exception Inner(Exception e) => e is TargetInvocationException or TypeInitializationException && e.InnerException is not null ? Inner(e.InnerException) : e;

    sealed record Snapshot(ImmutableArray<T> Items, FrozenDictionary<string, T> ById, DiagnosticList Problems);
}
