using System;
using GodotRL.Diagnostics;
using GodotRL.Discovery;
using GodotRL.Tensors;

namespace GodotRL.NN.Layers;

/// <summary>Result of <see cref="LayerType.Analyze"/>: output shape, parameters, state size, summary, problems.</summary>
public sealed record LayerReport(Shape? Output, int ParameterCount, int StateSize, string Summary, DiagnosticList Diagnostics);

/// <summary>
/// The layer descriptor. Synthesized from <c>[Layer]</c> module classes by <see cref="LayerModuleSource"/>;
/// written by hand only for composites with child graphs.
/// </summary>
public abstract class LayerType : Descriptor
{
    public abstract LayerCategory Category { get; }
    public abstract Type SettingsType { get; }
    public virtual int MinInputs => 1;
    public virtual int MaxInputs => 1;
    public virtual LayerExport ExportAs => LayerExport.Operations;
    public virtual bool IsRecurrent => false;
    /// <summary>What the editor's "Add layer" creates; null when the settings have required fields only.</summary>
    public virtual LayerSettings? EditorDefault => null;

    /// <summary>Shapes and parameter counts found on the shape device: nothing is allocated or computed.</summary>
    public abstract LayerReport Analyze(LayerSettings settings, ShapeList inputs);
    /// <summary>The module on <see cref="Devices.Device.Current"/>, zero-filled (initialization is a separate pass).</summary>
    public abstract Module Build(LayerSettings settings, ShapeList inputs);
    public abstract string Summary(LayerSettings settings);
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
