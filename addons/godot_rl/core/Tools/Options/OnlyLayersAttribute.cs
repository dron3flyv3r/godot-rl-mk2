using System;

namespace GodotRL.Tools;

/// <summary>On a <see cref="LayerRef"/> option: offers only layers made by one of these <c>[Layer]</c> classes.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class OnlyLayersAttribute(params Type[] layers) : Attribute
{
    public Type[] Layers { get; } = layers;
}
