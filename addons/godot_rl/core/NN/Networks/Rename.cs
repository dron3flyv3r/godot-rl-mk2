using System;

namespace GodotRL.NN.Networks;

/// <summary>
/// A module renamed or moved in a network script: its old path (it no longer exists in code) and the module now in
/// its place. A rename moves the whole subtree, so <c>body.layers.0.weight</c> loads as <c>torso.layers.0.weight</c>.
/// </summary>
public sealed record Rename(string OldPath, NetworkModule Module)
{
    public static Rename Of(string oldPath, NetworkModule module)
    {
        ArgumentException.ThrowIfNullOrEmpty(oldPath);
        ArgumentNullException.ThrowIfNull(module);
        return new(oldPath, module);
    }
}
