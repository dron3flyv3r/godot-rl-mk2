using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Reflection;
using GodotRL.NN.Graphs;

namespace GodotRL.NN.Networks;

/// <summary>
/// The modules of a built network script and their paths. A module's children are its instance fields of module type,
/// or arrays and <see cref="IReadOnlyList{T}"/>s of them, in declaration order (base class first). Each child is built
/// when it is reached, then walked, so a child that a parent's build makes is built before it is walked. A module
/// reached twice keeps its first path; two fields of one path name (<c>_torso</c> and <c>torso</c>) are
/// <c>network.bad_node</c>. Reflection runs here, at trace time only.
/// </summary>
internal sealed class ModuleTree
{
    readonly Dictionary<NetworkModule, string> _paths = new(ReferenceEqualityComparer.Instance);

    ModuleTree() { }

    public IReadOnlyDictionary<NetworkModule, string> Paths => _paths;

    /// <summary>Walks <paramref name="root"/> (already built); the root itself, when it is a module, has the path "".</summary>
    public static ModuleTree Walk(object root)
    {
        ArgumentNullException.ThrowIfNull(root);
        var tree = new ModuleTree();
        if (root is NetworkModule module)
        {
            module.Path = "";
            tree._paths.Add(module, "");
        }
        tree.Visit(root, "");
        return tree;
    }

    void Visit(object owner, string prefix)
    {
        foreach (var (field, name) in ChildFields.Of(owner.GetType()))
        {
            string path = prefix.Length == 0 ? name : prefix + "." + name;
            switch (field.GetValue(owner))
            {
                case NetworkModule child:
                    Add(child, path);
                    break;
                case IEnumerable list:
                    int index = 0;
                    foreach (var entry in list)
                    {
                        if (entry is NetworkModule item) Add(item, path + "." + index.ToString(System.Globalization.CultureInfo.InvariantCulture));
                        index++;
                    }
                    break;
            }
        }
    }

    void Add(NetworkModule module, string path)
    {
        if (!_paths.TryAdd(module, path)) return;
        module.Path = path;
        module.BuildForTrace();
        Visit(module, path);
    }

    /// <summary>The fields of a type that hold modules, with their path names, read once per type.</summary>
    static class ChildFields
    {
        static readonly ConcurrentDictionary<Type, (FieldInfo Field, string Name)[]> Cache = new();

        public static (FieldInfo Field, string Name)[] Of(Type type) => Cache.GetOrAdd(type, Scan);

        static (FieldInfo, string)[] Scan(Type type)
        {
            var chain = new List<Type>();
            for (var t = type; t is not null && t != typeof(object); t = t.BaseType) chain.Add(t);
            chain.Reverse();
            var fields = new List<(FieldInfo, string)>();
            var names = new Dictionary<string, FieldInfo>(StringComparer.Ordinal);
            foreach (var t in chain)
            {
                var declared = t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                Array.Sort(declared, (a, b) => a.MetadataToken.CompareTo(b.MetadataToken));
                foreach (var field in declared)
                {
                    if (!HoldsModules(field.FieldType)) continue;
                    string name = Module.SnakeCase(Module.MemberName(field));
                    if (!names.TryAdd(name, field))
                        throw NetworkTraceException.Of(NetworkGraph.BadNode, type.Name + "." + name,
                            $"The fields '{names[name].Name}' and '{field.Name}' of {type.Name} both give the module path '{name}'; rename one of them.",
                            name, null);
                    fields.Add((field, name));
                }
            }
            return fields.ToArray();
        }

        static bool HoldsModules(Type type) =>
            typeof(NetworkModule).IsAssignableFrom(type)
            || (type.IsArray && typeof(NetworkModule).IsAssignableFrom(type.GetElementType()))
            || ListElement(type) is { } element && typeof(NetworkModule).IsAssignableFrom(element);

        static Type? ListElement(Type type)
        {
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IReadOnlyList<>)) return type.GetGenericArguments()[0];
            foreach (var face in type.GetInterfaces())
                if (face.IsGenericType && face.GetGenericTypeDefinition() == typeof(IReadOnlyList<>)) return face.GetGenericArguments()[0];
            return null;
        }
    }
}
