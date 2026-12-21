using System.Linq;

namespace GodotRL.Models.Renaming;

/// <summary>A rename that would make a saved network load: its old module path, and the path of the module now in its place.</summary>
public sealed record RenameSuggestion(string From, string To)
{
    /// <summary>The <c>_renames()</c> line: <c>RLRename.of("torso.layers.2", torso.layers[2])</c>.</summary>
    public string GdScript => $"RLRename.of(\"{From}\", {Expression(To)})";

    /// <summary>The <c>Renames()</c> entry, with the module named by its path (its C# field name is the script's).</summary>
    public string CSharp => $"Rename.Of(\"{From}\", <the module at {To}>)";

    public override string ToString() => GdScript;

    /// <summary>A module path as a GDScript expression: list entries by index.</summary>
    static string Expression(string path) =>
        string.Concat(path.Split('.').Select((part, i) => part.All(char.IsAsciiDigit) ? $"[{part}]" : i == 0 ? part : "." + part));
}
