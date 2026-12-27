using System;
using System.Collections.Generic;
using System.Reflection;
using GodotRL.Devices;
using GodotRL.Diagnostics;
using GodotRL.Discovery;
using GodotRL.Tensors;

namespace GodotRL.NN.Layers;

/// <summary>Reads <c>[Layer]</c> module classes into layer types: built-in and outside layers alike.</summary>
public sealed class LayerModuleSource : DescriptorSource<LayerType>
{
    public override Type Marker => typeof(LayerAttribute);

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
        var constructor = type.GetConstructor([settings, typeof(ShapeList)]);
        if (constructor is null)
        {
            problems.Error(CatalogCodes.BadDeclaration, type.FullName ?? type.Name,
                $"A layer module needs a public constructor ({settings.Name} settings, ShapeList inputs).");
            yield break;
        }
        yield return new ModuleLayerType(type, settings, attribute, constructor);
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
internal sealed class ModuleLayerType(Type moduleType, Type settingsType, LayerAttribute attribute, ConstructorInfo constructor)
    : LayerType
{
    /// <summary>Rows of the zero batch <see cref="Analyze"/> runs on the shape device.</summary>
    const int AnalyzeRows = 2;

    readonly Func<LayerSettings, string>? _summary = SummaryOf(moduleType, settingsType);

    public Type ModuleType { get; } = moduleType;
    public override string Id => attribute.Id;
    public override string Label => attribute.Name ?? ModuleType.Name;
    public override LayerCategory Category => attribute.Category;
    public override Type SettingsType => settingsType;
    public override int MinInputs => attribute.MinInputs > 0 ? attribute.MinInputs : attribute.Inputs;
    public override int MaxInputs => attribute.MaxInputs > 0 ? attribute.MaxInputs : attribute.Inputs;
    public override LayerExport ExportAs => attribute.Export;
    public override bool KeepsUnits => attribute.KeepsUnits;
    public override bool IsRecurrent => !typeof(TensorModule).IsAssignableFrom(ModuleType);

    public override LayerReport Analyze(LayerSettings settings, ShapeList inputs)
    {
        var diagnostics = new DiagnosticList();
        string summary = Summary(settings);
        if (inputs.Count < MinInputs || inputs.Count > MaxInputs)
        {
            diagnostics.Error(LayerCodes.BadInput, Id,
                MinInputs == MaxInputs ? $"Takes {MinInputs} input(s); got {inputs.Count}."
                                       : $"Takes {MinInputs} to {MaxInputs} inputs; got {inputs.Count}.");
            return new LayerReport(null, 0, 0, summary, diagnostics);
        }
        try
        {
            using var device = ShapeDevice.Instance.Use();
            using var noGrad = Autograd.NoGrad();
            var module = Build(settings, inputs);
            int parameters = module.ParameterCount();
            var batch = new Tensor[inputs.Count];
            for (int i = 0; i < batch.Length; i++) batch[i] = Tensor.Zeros(Batched(inputs[i]));
            var x = batch.Length == 1 ? new LayerInputs(batch[0]) : new LayerInputs(batch);
            int stateSize = StateSizeOf(module);
            var output = module is TensorModule layer ? layer.Forward(x) : StepOnce(module, x, stateSize);
            return new LayerReport(Shape.Of(output.Shape[1..]), parameters, stateSize, summary, diagnostics) { Parameters = ShapesOf(module) };
        }
        catch (DiagnosticException e)
        {
            diagnostics.AddRange(e.Diagnostics);
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException)
        {
            diagnostics.Error(LayerCodes.Failed, Id, e.Message);
        }
        return new LayerReport(null, 0, 0, summary, diagnostics);
    }

    static ParameterShape[] ShapesOf(Module module)
    {
        var shapes = new List<ParameterShape>();
        using var specs = module.NamedSpecs().GetEnumerator();
        foreach (var (path, value) in module.NamedTensors())
        {
            specs.MoveNext();
            if (specs.Current.Value.Trainable) shapes.Add(new ParameterShape(path, Shape.Of(value.Shape)));
        }
        return [.. shapes];
    }

    static int[] Batched(Shape shape)
    {
        var dims = new int[shape.Rank + 1];
        dims[0] = AnalyzeRows;
        for (int i = 0; i < shape.Rank; i++) dims[i + 1] = shape[i];
        return dims;
    }

    static int StateSizeOf(Module module)
    {
        for (var t = module.GetType(); t is not null; t = t.BaseType)
            if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(RecurrentLayerModule<>))
                return (int)t.GetProperty(nameof(RecurrentLayerModule<LayerSettings>.StateSize))!.GetValue(module)!;
        return 0;
    }

    /// <summary>A memory module's output for one step from a zero state (its <c>Step</c>, found by reflection: build time only).</summary>
    static Tensor StepOnce(Module module, LayerInputs x, int stateSize)
    {
        var step = module.GetType().GetMethod(nameof(RecurrentLayerModule<LayerSettings>.Step))!;
        object?[] args = [x, Tensor.Zeros(AnalyzeRows, stateSize), null, default(ForwardContext)];
        try
        {
            return (Tensor)step.Invoke(module, args)!;
        }
        catch (TargetInvocationException e) when (e.InnerException is { } inner)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(inner).Throw();
            throw;
        }
    }

    public override Module Build(LayerSettings settings, ShapeList inputs)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(inputs);
        if (!SettingsType.IsInstanceOfType(settings))
            throw new ArgumentException($"Layer '{Id}' takes {SettingsType.Name}; got {settings.GetType().Name}.", nameof(settings));
        try
        {
            return (Module)constructor.Invoke([settings, inputs]);
        }
        catch (TargetInvocationException e) when (e.InnerException is { } inner)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(inner).Throw();
            throw;
        }
    }

    public override string Summary(LayerSettings settings) => _summary?.Invoke(settings) ?? Label;

    /// <summary>The module's optional <c>public static string Summary(TSettings)</c>, bound once.</summary>
    static Func<LayerSettings, string>? SummaryOf(Type moduleType, Type settingsType)
    {
        var method = moduleType.GetMethod("Summary", BindingFlags.Public | BindingFlags.Static, [settingsType]);
        if (method is null || method.ReturnType != typeof(string)) return null;
        var bind = typeof(ModuleLayerType).GetMethod(nameof(Bind), BindingFlags.NonPublic | BindingFlags.Static)!;
        return (Func<LayerSettings, string>)bind.MakeGenericMethod(settingsType).Invoke(null, [method])!;
    }

    static Func<LayerSettings, string> Bind<TSettings>(MethodInfo method) where TSettings : LayerSettings
    {
        var summary = method.CreateDelegate<Func<TSettings, string>>();
        return settings => summary((TSettings)settings);
    }
}
