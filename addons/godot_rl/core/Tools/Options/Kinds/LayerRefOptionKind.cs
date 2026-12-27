using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GodotRL.NN.Layers;

namespace GodotRL.Tools;

/// <summary>A layer of the tool's first model, of the layers <see cref="OnlyLayersAttribute"/> allows.</summary>
public sealed class LayerRefOptionKind : ChoiceOptionKind<LayerRef>
{
    public override string Id => "layer";
    public override string Label => "Layer";

    protected override IEnumerable<LayerRef> Choices(ToolOptionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return Allowed(context.Inputs.OfType<ModelNetwork>().FirstOrDefault()?.Layers ?? [], context.Property);
    }

    protected override string KeyOf(LayerRef value) => value.Id;
    protected override string LabelOf(LayerRef value) => value.Label;

    internal static IEnumerable<LayerRef> Allowed(IEnumerable<LayerRef> layers, PropertyInfo property) =>
        property.GetCustomAttribute<OnlyLayersAttribute>(inherit: true) is { } only
            ? layers.Where(layer => only.Layers.Contains(ClassOf(layer.Node.Layer)))
            : layers;

    internal static Type ClassOf(LayerType layer) => layer is ModuleLayerType module ? module.ModuleType : layer.GetType();
}
