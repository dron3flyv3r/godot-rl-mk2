using System;
using System.Collections.Generic;
using System.Reflection;
using GodotRL.Diagnostics;
using GodotRL.Discovery;
using GodotRL.Tensors;

namespace GodotRL.NN.Layers;

/// <summary>Reads <c>[Layer]</c> module classes into layer types: built-in and outside layers alike.</summary>
public sealed class LayerModuleSource : DescriptorSource<LayerType>
{
    public override IEnumerable<LayerType> From(Type type, DiagnosticList problems)
    {
        var attribute = type.GetCustomAttribute<LayerAttribute>(inherit: false);
        if (attribute is null) yield break;
        var settings = SettingsTypeOf(type);
        if (settings is null || type.IsAbstract)
        {
            problems.Error(CatalogCodes.BadDeclaration, type.FullName ?? type.Name,
                "[Layer] is on a class that is not a non-abstract LayerModule<TSettings> or RecurrentLayerModule<TSettings>.");
            yield break;
        }
        yield return new ModuleLayerType(type, settings, attribute);
    }

    static Type? SettingsTypeOf(Type type)
    {
        for (var t = type.BaseType; t is not null; t = t.BaseType)
            if (t.IsGenericType && (t.GetGenericTypeDefinition() == typeof(LayerModule<>)
                                    || t.GetGenericTypeDefinition() == typeof(RecurrentLayerModule<>)))
                return t.GetGenericArguments()[0];
        return null;
    }
}

/// <summary>The layer type behind one <c>[Layer]</c> module class.</summary>
internal sealed class ModuleLayerType(Type moduleType, Type settingsType, LayerAttribute attribute) : LayerType
{
    public Type ModuleType { get; } = moduleType;
    public override string Id => attribute.Id;
    public override string Label => attribute.Name ?? ModuleType.Name;
    public override LayerCategory Category => attribute.Category;
    public override Type SettingsType => settingsType;
    public override int MinInputs => attribute.MinInputs > 0 ? attribute.MinInputs : attribute.Inputs;
    public override int MaxInputs => attribute.MaxInputs > 0 ? attribute.MaxInputs : attribute.Inputs;
    public override LayerExport ExportAs => attribute.Export;
    public override bool IsRecurrent => !typeof(TensorModule).IsAssignableFrom(ModuleType);

    public override LayerReport Analyze(LayerSettings settings, ShapeList inputs) => throw new NotImplementedException();
    public override Module Build(LayerSettings settings, ShapeList inputs) => throw new NotImplementedException();
    public override string Summary(LayerSettings settings) => throw new NotImplementedException();
}
