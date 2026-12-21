using GodotRL.Diagnostics;
using GodotRL.Discovery;

namespace GodotRL.Codegen;

/// <summary>
/// A generated part of a guide page. The page marks the place with a <c>&lt;!-- generated: &lt;id&gt; --&gt;</c> line and
/// a <c>&lt;!-- /generated --&gt;</c> line, and <see cref="DocSectionEmitter"/> writes the section's text between them, so
/// the committed page is checked for staleness like any generated file. A new kind of section is a new subclass in an
/// assembly marked <c>[GodotRLExtension]</c>; outside ids need a dot.
/// </summary>
public abstract class DocSection : Descriptor
{
    /// <summary>The section's Markdown, read from the sources under <paramref name="projectRoot"/>; problems go to <paramref name="diagnostics"/>.</summary>
    public abstract string Render(string projectRoot, DiagnosticList diagnostics);
}
