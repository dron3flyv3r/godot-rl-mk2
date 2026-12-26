using System;
using System.Collections.Generic;
using System.Reflection;
using GodotRL.Algorithms;
using GodotRL.Config;
using GodotRL.Diagnostics;

namespace GodotRL.Discovery;

/// <summary>An algorithm as the catalog sees it: traits, config type, the generated Inspector leaf's name, a factory.</summary>
public sealed class AlgorithmKind : ConfigKind
{
    internal AlgorithmKind(Type algorithmType, Type configType, Type storeType, AlgorithmTraits traits)
    {
        AlgorithmType = algorithmType;
        ConfigType = configType;
        StoreType = storeType;
        Traits = traits;
    }

    public Type AlgorithmType { get; }
    public override Type ConfigType { get; }
    public Type StoreType { get; }
    public AlgorithmTraits Traits { get; }
    public override string Id => Traits.Id;
    public override string Label => Traits.Label;
    public override Type FamilyType => typeof(AlgorithmConfig);

    public static readonly DiagnosticCode UnknownConfig = new("catalog.unknown_config", Severity.Error,
        "No algorithm takes the given config type.",
        "Declare an Algorithm<TConfig, TStore> for it in an assembly marked [GodotRLExtension] (in code that extends GodotRL).");

    /// <summary>Calls the <c>(TConfig, AlgorithmSetup)</c> constructor (once per trainer).</summary>
    public Algorithm Create(AlgorithmConfig config, AlgorithmSetup setup)
    {
        if (!ConfigType.IsInstanceOfType(config))
            throw new ArgumentException($"{Id} takes a {ConfigType.Name}, not a {config.GetType().Name}.", nameof(config));
        try { return (Algorithm)AlgorithmType.GetConstructor([ConfigType, typeof(AlgorithmSetup)])!.Invoke([config, setup]); }
        catch (TargetInvocationException e) when (e.InnerException is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw();
            throw;
        }
    }

    /// <summary>The kind whose config type is the config's type or its nearest base (a subclassed config keeps its algorithm).</summary>
    public static AlgorithmKind For(AlgorithmConfig config)
    {
        for (var type = config.GetType(); type is not null && type != typeof(AlgorithmConfig); type = type.BaseType)
            foreach (var kind in Catalog<AlgorithmKind>.All)
                if (kind.ConfigType == type) return kind;
        throw DiagnosticException.Of(UnknownConfig, config.GetType().Name,
            $"No algorithm takes a {config.GetType().Name}; declare an Algorithm<{config.GetType().Name}, TStore> in an assembly marked [GodotRLExtension].");
    }
}

/// <summary>Reads <see cref="Algorithm{TConfig,TStore}"/> subclasses with a static <c>Traits</c> field into kinds.</summary>
public sealed class AlgorithmSource : DescriptorSource<AlgorithmKind>
{
    public override Type Marker => typeof(Algorithm);

    public static readonly DiagnosticCode MissingTraits = new("catalog.algorithm_traits", Severity.Error,
        "An algorithm class has no 'static readonly AlgorithmTraits Traits' field.",
        "Add the Traits field (in code that extends GodotRL).");
    public static readonly DiagnosticCode MissingConstructor = new("catalog.algorithm_constructor", Severity.Error,
        "An algorithm class has no public constructor taking its config and an AlgorithmSetup.",
        "Add 'public MyAlgorithm(MyConfig config, AlgorithmSetup setup)' (in code that extends GodotRL).");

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
