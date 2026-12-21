using System.Collections.Generic;
using GodotRL.Diagnostics;
using GodotRL.Discovery;

namespace GodotRL.Codegen;

/// <summary>
/// One kind of generated file. <see cref="Codegen.Generate"/> runs every emitter the catalog finds (built-ins first,
/// then by id), so a new kind of generated file is a new subclass in an assembly marked <c>[GodotRLExtension]</c>;
/// outside emitters need a dotted id. An emitter returns its files and reports problems; it writes nothing.
/// </summary>
public abstract class CodegenEmitter : Descriptor
{
    /// <summary>The files this emitter owns for <paramref name="target"/>, read from <paramref name="projectRoot"/> as needed.</summary>
    public abstract IEnumerable<GeneratedFile> Emit(GenerateTarget target, string projectRoot, DiagnosticList diagnostics);
}
