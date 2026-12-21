namespace GodotRL.NN.Networks;

/// <summary>
/// A part of a network script: a layer, a composite (a sequence of layers, or the user's own), or the network.
/// Its children are its fields (and list entries) of module type, found when the network is traced; a child's
/// <see cref="Path"/> is the field name in snake_case under its parent's (<c>torso.layers.0</c>), as weight paths are.
/// </summary>
public abstract class NetworkModule
{
    /// <summary>Where the module sits in its network; set by the tracer before <c>forward()</c> runs, empty until then.</summary>
    public string Path { get; internal set; } = "";

    /// <summary>Makes the children. Called by the tracer once the module's settings are final (after Godot sets exports).</summary>
    protected virtual void Build() { }

    internal void BuildForTrace() => Build();
}
