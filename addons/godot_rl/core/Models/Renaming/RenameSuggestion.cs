using GodotRL.NN.Networks;

namespace GodotRL.Models.Renaming;

/// <summary>A rename that would make a saved network load: its old module path, and the path of the module now in its place.</summary>
public sealed record RenameSuggestion(string From, string To)
{
    /// <summary>The rename as the network's script writes it: <c>RLRename.of("torso.layers.2", torso.layers[2])</c>.</summary>
    public string In(NetworkLanguage language) => language.Rename(From, To);

    public override string ToString() => $"{From} → {To}";
}
