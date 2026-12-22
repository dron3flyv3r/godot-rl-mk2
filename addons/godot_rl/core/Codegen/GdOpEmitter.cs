using System.Collections.Generic;
using System.Linq;
using System.Text;
using GodotRL.Diagnostics;
using GodotRL.Discovery;
using GodotRL.NN.Layers;
using GodotRL.Tensors;

namespace GodotRL.Codegen;

/// <summary>
/// Writes the ops a GDScript network script names, from the built-in op catalog: <c>RLOp</c> (one typed
/// <c>RLOpKind</c> per elementwise and binary op, for <c>RLTensor.map()</c>, <c>RLTensor.binary()</c> and a layer's
/// activation, and the Inspector choice of activations) and <c>RLActivation</c> (each activation as its own map layer,
/// for an <c>RLSequential</c>).
/// </summary>
public sealed class GdOpEmitter : CodegenEmitter
{
    internal const string OpPath = GdLayerClassEmitter.PluginFolder + "/rl_op.gd";
    internal const string ActivationPath = GdLayerClassEmitter.PluginFolder + "/rl_activation.gd";

    public override string Id => "gd_ops";

    public override IEnumerable<GeneratedFile> Emit(GenerateTarget target, string projectRoot, DiagnosticList diagnostics)
    {
        if (target != GenerateTarget.Plugin) yield break;
        yield return Ops();
        if (Catalog<LayerType>.All.FirstOrDefault(l => l.SettingsType == typeof(MapSettings)) is { } map && GdLayerClassEmitter.HasClass(map))
            yield return Activations(GdLayerClassEmitter.ClassName(map));
    }

    static GeneratedFile Ops()
    {
        var b = new StringBuilder();
        b.Append(GeneratedFile.GdHeader).Append('\n');
        b.Append("@tool\n");
        b.Append("class_name RLOp\n");
        b.Append("extends RefCounted\n");
        b.Append("## The ops a network script names (RLOpKind): elementwise ops for RLTensor.map() and a layer's activation,\n");
        b.Append("## binary ops for RLTensor.binary(). Generated from the built-in C# op catalog.\n");
        b.Append('\n');
        var ops = Catalog<OpKind>.All.Where(IsNetworkOp).ToArray();
        foreach (var op in ops)
        {
            b.Append("## ").Append(op.Label).Append(op.Family == OpFamily.Binary ? ": takes two values" : "").Append('\n');
            b.Append("static var ").Append(GdText.Upper(op.Id)).Append(" := RLOpKind.named(").Append(GdText.Name(op.Id)).Append(")\n");
        }
        b.Append("## Every op above.\n");
        b.Append("static var ALL: Array[RLOpKind] = [").Append(string.Join(", ", ops.Select(op => GdText.Upper(op.Id)))).Append("]\n");
        b.Append("## The ops a layer may take as its activation, as an Inspector choice (read it with of()):\n");
        b.Append("## @export_custom(PROPERTY_HINT_ENUM, RLOp.ACTIVATION_HINT) var activation: StringName = &\"relu\"\n");
        b.Append("const ACTIVATION_HINT := ").Append(GdText.Literal(string.Join(",", OpGdLists.Activations()))).Append("\n\n\n");
        b.Append("## The op of an id, such as an Inspector choice of ACTIVATION_HINT; null for an id that is none of them.\n");
        b.Append("static func of(id: StringName) -> RLOpKind:\n");
        b.Append("\tfor op in ALL:\n");
        b.Append("\t\tif op.id == id:\n");
        b.Append("\t\t\treturn op\n");
        b.Append("\treturn null\n");
        return new GeneratedFile(OpPath, b.ToString());
    }

    static GeneratedFile Activations(string mapClass)
    {
        var b = new StringBuilder();
        b.Append(GeneratedFile.GdHeader).Append('\n');
        b.Append("@tool\n");
        b.Append("class_name RLActivation\n");
        b.Append("extends RefCounted\n");
        b.Append("## Each activation as a layer of its own, for a list of layers:\n");
        b.Append("##     RLSequential.new([RLConv2D.new(16, 3, 3), RLActivation.relu(), RLFlatten.new()])\n");
        b.Append("##\n");
        b.Append("## Generated from the built-in ops with the activation trait; each is a map node.\n");
        foreach (string id in OpGdLists.Activations())
        {
            b.Append("\n\n");
            b.Append("## The ").Append(id).Append(" activation as a layer of its own.\n");
            b.Append("static func ").Append(id).Append("() -> ").Append(mapClass).Append(":\n");
            b.Append("\treturn ").Append(mapClass).Append(".new(RLOp.").Append(GdText.Upper(id)).Append(")\n");
        }
        return new GeneratedFile(ActivationPath, b.ToString());
    }

    static bool IsNetworkOp(OpKind op) => op.IsBuiltin && op.Family is OpFamily.Map or OpFamily.Binary;
}
