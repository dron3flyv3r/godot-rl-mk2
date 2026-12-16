using System.Linq;
using Godot;
using GodotRL.Config;
using GodotRL.Diagnostics;
using GodotRL.Discovery;
using GodotRL.Optim;

namespace GodotRL;

/// <summary>
/// What the Inspector says about an algorithm or optimizer config before a run: the kind's label ("PPO", "Adam") and the
/// problems the core finds in the Inspector's values (the check a run starts with). Loaded by the editor's GDScript by its
/// script path; the plugin's editor code reaches no C# type directly, so it also loads without .NET.
/// </summary>
public partial class ConfigInspection : RefCounted
{
    /// <summary>{label: String, problems: Array of RLDiagnostic.from_dict forms} for an <c>RLAlgorithmConfig</c> or <c>RLOptimizerConfig</c>.</summary>
    public Godot.Collections.Dictionary Inspect(Resource config)
    {
        var diagnostics = new DiagnosticList();
        object? core = config switch
        {
            IConfigLeaf<AlgorithmConfig> algorithm => algorithm.ToCore(diagnostics),
            IConfigLeaf<OptimizerConfig> optimizer => CheckedPart(optimizer, diagnostics),
            _ => null,
        };
        return new Godot.Collections.Dictionary
        {
            ["label"] = core is null ? "" : LabelOf(core),
            ["problems"] = EditorProblems.Of(diagnostics),
        };
    }

    static OptimizerConfig CheckedPart(IConfigLeaf<OptimizerConfig> leaf, DiagnosticList diagnostics)
    {
        var core = leaf.ToCore(diagnostics);
        ConfigSchema.Of(core.GetType()).Check(core, diagnostics);
        return core;
    }

    static string LabelOf(object core)
    {
        for (var type = core.GetType(); type is not null; type = type.BaseType)
            foreach (var kind in ConfigKinds.All)
                if (kind.ConfigType == type) return kind.Label;
        return "";
    }
}
