using System;
using System.Collections.Generic;
using GodotRL.Diagnostics;
using GodotRL.Discovery;
using GodotRL.Tensors;

namespace GodotRL.NN.Layers;

/// <summary>
/// Result of <see cref="LayerType.Analyze"/>: output shape, parameters (their count and, when found, each one's shape in
/// the layer's order), state size, summary, problems.
/// </summary>
public sealed record LayerReport(Shape? Output, int ParameterCount, int StateSize, string Summary, DiagnosticList Diagnostics)
{
    public IReadOnlyList<ParameterShape> Parameters { get; init; } = [];
}

/// <summary>
/// The layer descriptor. Synthesized from <c>[Layer]</c> module classes by <see cref="LayerModuleSource"/>;
/// written by hand only for composites with child graphs.
/// </summary>
[GdCatalog("KERNELS", KernelBases = ["RLLayerKernel", "RLRecurrentKernel"], KernelScripts = "LAYER_KERNEL_SCRIPTS")]
public abstract class LayerType : Descriptor
{
    public abstract LayerCategory Category { get; }
    public abstract Type SettingsType { get; }
    public virtual int MinInputs => 1;
    public virtual int MaxInputs => 1;
    public virtual LayerExport ExportAs => LayerExport.Operations;
    public virtual bool IsRecurrent => false;
    /// <summary>See <see cref="LayerAttribute.KeepsUnits"/>.</summary>
    public virtual bool KeepsUnits => false;
    /// <summary>Only a layer exported as its own node runs as a GDScript kernel; the others lower to operations.</summary>
    public override bool NeedsGdKernel => ExportAs == LayerExport.Node;
    /// <summary>What the editor's "Add layer" creates; null when the settings have required fields only.</summary>
    public virtual LayerSettings? EditorDefault => null;

    /// <summary>Shapes and parameter counts found on the shape device: nothing is allocated or computed.</summary>
    public abstract LayerReport Analyze(LayerSettings settings, ShapeList inputs);
    /// <summary>The module on <see cref="Devices.Device.Current"/>, zero-filled (initialization is a separate pass).</summary>
    public abstract Module Build(LayerSettings settings, ShapeList inputs);
    public abstract string Summary(LayerSettings settings);

    /// <summary>The layer type that takes <paramref name="settings"/>' type; a miss is <c>layer.unknown_settings</c>.</summary>
    public static LayerType Of(LayerSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        foreach (var layer in Catalog<LayerType>.All)
            if (layer.SettingsType == settings.GetType()) return layer;
        throw DiagnosticException.Of(LayerCodes.UnknownSettings, settings.GetType().Name, $"No layer type takes {settings.GetType().Name}.");
    }
}

/// <summary>A layer type with typed settings.</summary>
public abstract class LayerType<TSettings> : LayerType where TSettings : LayerSettings
{
    public sealed override Type SettingsType => typeof(TSettings);
    public sealed override LayerReport Analyze(LayerSettings settings, ShapeList inputs) => Analyze((TSettings)settings, inputs);
    public sealed override Module Build(LayerSettings settings, ShapeList inputs) => Build((TSettings)settings, inputs);
    public sealed override string Summary(LayerSettings settings) => Summary((TSettings)settings);

    public abstract LayerReport Analyze(TSettings settings, ShapeList inputs);
    public abstract Module Build(TSettings settings, ShapeList inputs);
    public abstract string Summary(TSettings settings);
}
