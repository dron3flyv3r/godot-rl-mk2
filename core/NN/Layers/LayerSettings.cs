namespace GodotRL.NN.Layers;

/// <summary>
/// Base record of a layer's settings. One settings type per layer type; its <c>[Hyper]</c> properties are the
/// one declaration of the layer's fields (inspector, validation, file form).
/// </summary>
public abstract record LayerSettings;
