using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using GodotRL.Diagnostics;
using GodotRL.Discovery;

namespace GodotRL.Codegen;

/// <summary>
/// Fills the generated sections of the plugin's guide pages (<see cref="DocSection"/>): every Markdown file below
/// <see cref="Folder"/> with a section marker comes back with each section rewritten from its source. The rest of the
/// page is left as written.
/// </summary>
public sealed class DocSectionEmitter : CodegenEmitter
{
    /// <summary>The guide pages, relative to the root of the project the plugin is developed in.</summary>
    public const string Folder = "plugin/godot-rl-mk2/docs";
    public const string BeginPrefix = "<!-- generated: ";
    public const string BeginSuffix = " -->";
    public const string End = "<!-- /generated -->";

    public static readonly DiagnosticCode UnknownSection = new("codegen.unknown_doc_section", Severity.Error,
        "A guide page marks a generated section whose id no DocSection has.",
        "Fix the id in the page's '<!-- generated: <id> -->' line, or add the DocSection that renders it.");
    public static readonly DiagnosticCode UnclosedSection = new("codegen.unclosed_doc_section", Severity.Error,
        "A guide page opens a generated section and never closes it.",
        "Put a '<!-- /generated -->' line after the section's '<!-- generated: <id> -->' line.");

    public override string Id => "doc_sections";

    public override IEnumerable<GeneratedFile> Emit(GenerateTarget target, string projectRoot, DiagnosticList diagnostics)
    {
        string folder = Path.Combine(projectRoot, Folder);
        if (target != GenerateTarget.Plugin || !Directory.Exists(folder)) yield break;
        var rendered = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string file in Directory.EnumerateFiles(folder, "*.md", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            string text = File.ReadAllText(file, Encoding.UTF8);
            if (!text.Contains(BeginPrefix, StringComparison.Ordinal)) continue;
            string path = Path.GetRelativePath(projectRoot, file).Replace('\\', '/');
            if (Fill(text, path, id => Section(id, projectRoot, rendered, diagnostics), diagnostics) is { } filled)
                yield return new GeneratedFile(path, filled);
        }
    }

    /// <summary>
    /// <paramref name="page"/> with every section's lines replaced by <paramref name="render"/>'s text for its id (null:
    /// unknown, the old lines stay); null when a section is not closed.
    /// </summary>
    public static string? Fill(string page, string path, Func<string, string?> render, DiagnosticList diagnostics)
    {
        var lines = page.Split('\n');
        var b = new StringBuilder(page.Length);
        for (int i = 0; i < lines.Length; i++)
        {
            Append(b, lines[i], i == lines.Length - 1);
            if (SectionId(lines[i]) is not { } id) continue;
            int end = Array.FindIndex(lines, i + 1, line => line.Trim() == End);
            if (end < 0)
            {
                diagnostics.Error(UnclosedSection, $"{path}:{i + 1}", $"The section '{id}' has no '{End}' line.");
                return null;
            }
            if (render(id) is { } text) b.Append(text.Trim('\n')).Append('\n');
            else
            {
                diagnostics.Error(UnknownSection, $"{path}:{i + 1}", $"No DocSection has the id '{id}'.");
                for (int kept = i + 1; kept < end; kept++) b.Append(lines[kept]).Append('\n');
            }
            i = end - 1;
        }
        return b.ToString();
    }

    static string? SectionId(string line)
    {
        string trimmed = line.Trim();
        return trimmed.StartsWith(BeginPrefix, StringComparison.Ordinal) && trimmed.EndsWith(BeginSuffix, StringComparison.Ordinal)
            ? trimmed[BeginPrefix.Length..^BeginSuffix.Length].Trim()
            : null;
    }

    static void Append(StringBuilder b, string line, bool last)
    {
        b.Append(line);
        if (!last) b.Append('\n');
    }

    static string? Section(string id, string projectRoot, Dictionary<string, string> rendered, DiagnosticList diagnostics)
    {
        if (rendered.TryGetValue(id, out var text)) return text;
        if (!Catalog<DocSection>.TryGet(id, out var section)) return null;
        rendered[id] = text = section.Render(projectRoot, diagnostics);
        return text;
    }
}
