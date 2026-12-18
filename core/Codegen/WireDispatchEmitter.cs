using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using GodotRL.Diagnostics;
using GodotRL.Distributed.Wire;

namespace GodotRL.Codegen;

/// <summary>
/// Writes the protocol's dispatch from every message struct of the core (<see cref="IWireMessage{TSelf}"/>):
/// <see cref="HandlerPath"/> (a handler base with one <c>On</c> per message) and <see cref="DispatchPath"/> (id → decode
/// → <c>On</c>). A new message is one new struct; two messages with one id are reported and left out.
/// </summary>
public sealed class WireDispatchEmitter : CodegenEmitter
{
    public const string HandlerPath = "addons/godot_rl/core/Distributed/Wire/Generated/WireHandler.cs";
    public const string DispatchPath = "addons/godot_rl/core/Distributed/Wire/Generated/WireDispatch.cs";

    public static readonly DiagnosticCode DuplicateId = new("codegen.duplicate_wire_id", Severity.Error,
        "Two protocol messages have the same id, so neither can be told apart on the wire.",
        "Give one of the messages a free id (and raise WireProtocol.Version).");

    public override string Id => "wire_dispatch";

    public override IEnumerable<GeneratedFile> Emit(GenerateTarget target, string projectRoot, DiagnosticList diagnostics)
    {
        if (target != GenerateTarget.Plugin) yield break;
        var messages = Messages(typeof(IWireMessage<>).Assembly, diagnostics);
        yield return Handler(messages);
        yield return Dispatch(messages);
    }

    /// <summary>The message structs of <paramref name="assembly"/> by id; reflection runs only when generating.</summary>
    public static IReadOnlyList<(byte Id, Type Type)> Messages(Assembly assembly, DiagnosticList diagnostics)
    {
        var found = assembly.GetTypes()
            .Where(t => t.IsValueType && t.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IWireMessage<>) && i.GetGenericArguments()[0] == t))
            .Select(t => ((byte)t.GetProperty("Id", BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!, t))
            .OrderBy(m => m.Item1).ThenBy(m => m.t.FullName, StringComparer.Ordinal)
            .ToList();
        var kept = new List<(byte, Type)>();
        foreach (var group in found.GroupBy(m => m.Item1))
        {
            if (group.Count() > 1)
            {
                diagnostics.Error(DuplicateId, group.Key.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    $"Messages {string.Join(", ", group.Select(m => m.t.Name))} all have id {group.Key}.");
                continue;
            }
            kept.Add(group.Single());
        }
        return kept;
    }

    static GeneratedFile Handler(IReadOnlyList<(byte Id, Type Type)> messages)
    {
        var b = Header();
        b.Append("/// <summary>\n");
        b.Append("/// Receives decoded messages from <see cref=\"WireDispatch\"/>: override <c>On</c> for each message a side expects. One it does\n");
        b.Append("/// not expect goes to <see cref=\"Unexpected\"/>, which by default is a format error (the channel closes).\n");
        b.Append("/// </summary>\n");
        b.Append("public abstract class WireHandler\n{\n");
        foreach (var (id, type) in messages)
            b.Append("    public virtual void On(in ").Append(type.Name).Append(" message) => Unexpected(").Append(type.Name).Append(".Id);\n");
        b.Append('\n');
        b.Append("    protected virtual void Unexpected(byte id) => throw new WireFormatException($\"Message {id} is not expected here.\");\n");
        b.Append("}\n");
        return new GeneratedFile(HandlerPath, b.ToString());
    }

    static GeneratedFile Dispatch(IReadOnlyList<(byte Id, Type Type)> messages)
    {
        var b = Header();
        b.Append("/// <summary>Decodes one message by its id byte and hands it to a <see cref=\"WireHandler\"/>; an unknown id or a bad layout throws <see cref=\"WireFormatException\"/>.</summary>\n");
        b.Append("public static class WireDispatch\n{\n");
        b.Append("    public static void Dispatch(ReadOnlyMemory<byte> message, WireHandler handler)\n    {\n");
        b.Append("        byte id = WireMessages.IdOf(message.Span);\n");
        b.Append("        var reader = new WireReader(message[1..]);\n");
        b.Append("        switch (id)\n        {\n");
        foreach (var (id, type) in messages)
        {
            b.Append("            case ").Append(id.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append(":\n            {\n");
            b.Append("                var decoded = ").Append(type.Name).Append(".Read(ref reader);\n");
            b.Append("                reader.ExpectEnd();\n");
            b.Append("                handler.On(decoded);\n");
            b.Append("                return;\n            }\n");
        }
        b.Append("            default:\n                throw new WireFormatException($\"Message id {id} is unknown.\");\n");
        b.Append("        }\n    }\n}\n");
        return new GeneratedFile(DispatchPath, b.ToString());
    }

    static StringBuilder Header()
    {
        var b = new StringBuilder();
        b.Append(GeneratedFile.CsHeader).Append('\n');
        b.Append("using System;\n");
        b.Append("using GodotRL.Distributed.Messages;\n\n");
        b.Append("namespace GodotRL.Distributed.Wire;\n\n");
        return b;
    }
}
