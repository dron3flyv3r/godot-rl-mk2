using System.Linq;
using Godot;
using GodotRL.Codegen;
using GodotRL.Diagnostics;

namespace GodotRL;

/// <summary>
/// Runs <see cref="Codegen.Codegen"/> for a game project (<see cref="GenerateTarget.Project"/>): the leaves of outside
/// algorithm and optimizer configs and of outside leaf templates. Loaded by path from the editor's GDScript
/// (<c>rl_generate_code_action.gd</c>) when .NET is there.
/// </summary>
[Tool]
public partial class ProjectCodegen : RefCounted
{
    string[] _problems = [];

    /// <summary>The generated files (relative to <paramref name="projectRoot"/>) whose text on disk differs or is missing.</summary>
    public string[] StalePaths(string projectRoot)
    {
        string root = ProjectSettings.GlobalizePath(projectRoot);
        return Codegen.Codegen.StalePaths(Generate(root), root).ToArray();
    }

    /// <summary>Writes the stale files only; returns their paths (relative to <paramref name="projectRoot"/>).</summary>
    public string[] WriteStale(string projectRoot)
    {
        string root = ProjectSettings.GlobalizePath(projectRoot);
        var files = Generate(root);
        var stale = Codegen.Codegen.StalePaths(files, root).ToHashSet();
        Codegen.Codegen.Write(files.Where(f => stale.Contains(f.Path)), root);
        return [.. stale];
    }

    /// <summary>What the last run found wrong (errors and warnings, formatted).</summary>
    public string[] Problems() => _problems;

    GeneratedFile[] Generate(string root)
    {
        var diagnostics = new DiagnosticList();
        var files = Codegen.Codegen.Generate(GenerateTarget.Project, root, diagnostics).ToArray();
        _problems = diagnostics.All.Where(d => d.Severity != Severity.Info).Select(d => d.ToString()).ToArray();
        return files;
    }
}
