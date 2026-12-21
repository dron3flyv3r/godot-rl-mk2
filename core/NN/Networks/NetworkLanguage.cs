using System;
using System.Linq;

namespace GodotRL.NN.Networks;

/// <summary>
/// The language a network script is written in, as far as the plugin writes code back to its user: the method that lists
/// renames and one rename in that language's syntax (a suggestion that would load a saved network).
/// </summary>
public abstract class NetworkLanguage
{
    public static readonly NetworkLanguage CSharp = new CSharpLanguage();
    public static readonly NetworkLanguage GdScript = new GdScriptLanguage();

    public abstract string Name { get; }
    /// <summary>The method a network lists its renames in: <c>_renames()</c>, <c>Renames()</c>.</summary>
    public abstract string RenamesMethod { get; }

    /// <summary>One rename of <paramref name="from"/> (a saved module path) to the module at <paramref name="to"/> today.</summary>
    public abstract string Rename(string from, string to);

    public override string ToString() => Name;

    sealed class CSharpLanguage : NetworkLanguage
    {
        public override string Name => "C#";
        public override string RenamesMethod => "Renames()";

        /// <summary>The module by its path: its field names are the script's, which a path does not tell.</summary>
        public override string Rename(string from, string to) => $"Rename.Of(\"{from}\", <the module at {to}>)";
    }

    sealed class GdScriptLanguage : NetworkLanguage
    {
        public override string Name => "GDScript";
        public override string RenamesMethod => "_renames()";

        /// <summary>The module as a GDScript expression, list entries by index: <c>torso.layers[2]</c>.</summary>
        public override string Rename(string from, string to) => $"RLRename.of(\"{from}\", {Expression(to)})";

        static string Expression(string path) =>
            string.Concat(path.Split('.').Select((part, i) => part.All(char.IsAsciiDigit) ? $"[{part}]" : i == 0 ? part : "." + part));
    }
}
