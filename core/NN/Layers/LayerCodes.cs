using GodotRL.Diagnostics;

namespace GodotRL.NN.Layers;

/// <summary>Problems a layer reports while it is analysed or built (declared outside the generic <see cref="LayerModule{TSettings}"/>).</summary>
public static class LayerCodes
{
    public static readonly DiagnosticCode BadInput = new("layer.bad_input", Severity.Error,
        "A network layer got inputs of a shape it does not take.",
        "Check the network: the layer's input must have the shape it expects (the message says which).");
    /// <summary>Building or running the layer on the shape device failed.</summary>
    public static readonly DiagnosticCode Failed = new("layer.failed", Severity.Error,
        "A network layer could not be built; the message holds the error.",
        "Fix the layer's settings the message names.");
    /// <summary>Settings whose record no installed layer type takes.</summary>
    public static readonly DiagnosticCode UnknownSettings = new("layer.unknown_settings", Severity.Error,
        "A network uses layer settings that no installed layer type takes.",
        "Use settings of an installed layer type (a [Layer] class with that settings record).");
}
