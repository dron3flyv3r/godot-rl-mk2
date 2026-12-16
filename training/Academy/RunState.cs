using System.Collections.Generic;
using System.IO;
using GodotRL.Diagnostics;
using GodotRL.State;

namespace GodotRL.Academy;

/// <summary>
/// The run-level state tree (<c>modules/&lt;name&gt;</c> children from <see cref="RunSetup.State"/>): written to
/// <c>RunFolder.RunState</c> whenever a session writes a checkpoint (an internal callback's <c>OnCheckpoint</c>),
/// loaded on resume after every module's <c>ConfigureRun</c>.
/// </summary>
internal sealed class RunState
{
    readonly Dictionary<RLAcademyModule, StateTree> _modules = new();
    StateTree? _moduleRoot;

    public StateTree Tree { get; } = new();

    /// <summary>The module's child <c>modules/&lt;module name&gt;</c>, made on first use.</summary>
    public StateTree ForModule(RLAcademyModule module)
    {
        if (_modules.TryGetValue(module, out var tree)) return tree;
        _moduleRoot ??= Tree.Child("modules");
        return _modules[module] = _moduleRoot.Child(StateNameOf(module.Name));
    }

    /// <summary>Writes the tree to <paramref name="path"/> through a temporary file, so a reader never sees half of it.</summary>
    public void Write(string path)
    {
        var writer = new StateWriter();
        Tree.Save(writer);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temporary = path + ".tmp";
        File.WriteAllBytes(temporary, writer.ToBytes());
        File.Move(temporary, path, overwrite: true);
    }

    /// <summary>False when there is no file; a file that does not fit the tree is reported in <paramref name="diagnostics"/>.</summary>
    public bool TryLoad(string path, Diagnostics.DiagnosticList diagnostics)
    {
        if (!File.Exists(path)) return false;
        try
        {
            Tree.Load(StateReader.FromBytes(File.ReadAllBytes(path), diagnostics));
            return !diagnostics.HasErrors;
        }
        catch (DiagnosticException problem)
        {
            diagnostics.AddRange(problem.Diagnostics);
            return false;
        }
    }

    /// <summary>A node name as a state name: lowercase snake_case.</summary>
    internal static string StateNameOf(string nodeName)
    {
        var name = new System.Text.StringBuilder();
        foreach (char c in nodeName)
        {
            if (char.IsUpper(c) && name.Length > 0 && name[^1] != '_') name.Append('_');
            name.Append(char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : '_');
        }
        return name.Length > 0 ? name.ToString() : "module";
    }
}
