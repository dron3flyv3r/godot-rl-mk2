using System;
using System.Collections.Generic;
using System.Reflection;
using GodotRL.Algorithms;
using GodotRL.Config;
using GodotRL.Diagnostics;

namespace GodotRL.Discovery;

/// <summary>An algorithm as the catalog sees it: traits, config type, the generated Inspector leaf's name, a factory.</summary>
public sealed class AlgorithmKind : Descriptor
{
    internal AlgorithmKind(Type algorithmType, Type configType, Type storeType, AlgorithmTraits traits)
    {
        AlgorithmType = algorithmType;
        ConfigType = configType;
        StoreType = storeType;
        Traits = traits;
    }

    public Type AlgorithmType { get; }
    public Type ConfigType { get; }
    public Type StoreType { get; }
    public AlgorithmTraits Traits { get; }
    public override string Id => Traits.Id;
    public override string Label => Traits.Label;
    /// <summary>The generated Inspector resource: <c>"RL" + ConfigType.Name</c> (RLPpoConfig).</summary>
    public string LeafName => "RL" + ConfigType.Name;
    public Data.LearningMode Learning => typeof(Data.Rollout).IsAssignableFrom(StoreType) ? Data.LearningMode.OnPolicy : Data.LearningMode.OffPolicy;

    /// <summary>Calls the <c>(TConfig, AlgorithmSetup)</c> constructor.</summary>
    public Algorithm Create(AlgorithmConfig config, AlgorithmSetup setup) => throw new NotImplementedException();

    public static AlgorithmKind For(AlgorithmConfig config) => throw new NotImplementedException();
}

/// <summary>Reads <see cref="Algorithm{TConfig,TStore}"/> subclasses with a static <c>Traits</c> field into kinds.</summary>
public sealed class AlgorithmSource : DescriptorSource<AlgorithmKind>
{
    public static readonly DiagnosticCode MissingTraits = new("catalog.algorithm_traits");
    public static readonly DiagnosticCode MissingConstructor = new("catalog.algorithm_constructor");

    public override IEnumerable<AlgorithmKind> From(Type type, DiagnosticList problems)
    {
        if (type.IsAbstract || type.IsGenericTypeDefinition) yield break;
        var generic = AlgorithmBaseOf(type);
        if (generic is null) yield break;
        var args = generic.GetGenericArguments();
        var name = type.FullName ?? type.Name;
        var field = type.GetField("Traits", BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly);
        if (field is null || !field.IsInitOnly || field.FieldType != typeof(AlgorithmTraits) || field.GetValue(null) is not AlgorithmTraits traits)
        {
            problems.Error(MissingTraits, name, "An algorithm needs 'public static readonly AlgorithmTraits Traits'.");
            yield break;
        }
        if (type.GetConstructor([args[0], typeof(AlgorithmSetup)]) is null)
        {
            problems.Error(MissingConstructor, name, $"An algorithm needs a public constructor ({args[0].Name} config, AlgorithmSetup setup).");
            yield break;
        }
        yield return new AlgorithmKind(type, args[0], args[1], traits);
    }

    static Type? AlgorithmBaseOf(Type type)
    {
        for (var t = type.BaseType; t is not null; t = t.BaseType)
            if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(Algorithm<,>))
                return t;
        return null;
    }
}
