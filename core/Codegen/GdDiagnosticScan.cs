using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using GodotRL.Diagnostics;

namespace GodotRL.Codegen;

/// <summary>
/// Finds the diagnostic codes of the plugin's GDScript by reading its scripts. In GDScript a diagnostic code is a
/// dotted StringName (<c>&amp;"agent.no_model"</c>), declared as a const whose <c>##</c> doc lines describe it:
/// <code>
/// ## Error: what went wrong, in one sentence.
/// ## Fix: what to change.
/// const NO_MODEL := &amp;"agent.no_model"
/// </code>
/// The first line starts with the severity (<c>Info</c>, <c>Warning</c> or <c>Error</c>); either part may go on over
/// more <c>##</c> lines, and doc lines above the severity line are left out. A dotted StringName elsewhere in code is
/// an inline report of a code. Generated scripts are skipped (their template declares what they hold).
/// </summary>
public static partial class GdDiagnosticScan
{
    /// <summary>The scripts read, relative to the project root.</summary>
    public const string Folder = "addons/godot_rl";
    public const string FixPrefix = "Fix:";

    public static readonly DiagnosticCode BadDescription = new("codegen.bad_diagnostic_description", Severity.Warning,
        "The doc lines above a GDScript diagnostic code have a severity line without a fix, or a fix without a severity line.",
        "Write both: '## Error: <what went wrong>' (or Info, Warning) and then '## Fix: <what to change>', right above the const.");

    public static IReadOnlyList<GdDiagnosticCode> Find(string projectRoot, DiagnosticList diagnostics)
    {
        string folder = Path.Combine(projectRoot, Folder);
        if (!Directory.Exists(folder)) return [];
        var found = new List<GdDiagnosticCode>();
        foreach (string file in Directory.EnumerateFiles(folder, "*.gd", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            string[] lines = File.ReadAllLines(file, Encoding.UTF8);
            if (lines.Length > 0 && lines[0] == GeneratedFile.GdHeader) continue;
            string resPath = "res://" + Path.GetRelativePath(projectRoot, file).Replace('\\', '/');
            found.AddRange(Read(lines, resPath, diagnostics));
        }
        return found;
    }

    /// <summary>The codes one script names, in line order.</summary>
    public static IEnumerable<GdDiagnosticCode> Read(IReadOnlyList<string> lines, string resPath, DiagnosticList diagnostics)
    {
        for (int i = 0; i < lines.Count; i++)
        {
            string where = $"{resPath}:{i + 1}";
            string code = CodePart(lines[i]);
            if (ConstDeclaration().Match(code) is { Success: true } declared)
            {
                yield return new GdDiagnosticCode(declared.Groups["name"].Value, where, true, Describe(DocLinesAbove(lines, i), where, diagnostics));
                continue;
            }
            foreach (Match inline in CodeLiteral().Matches(code))
                yield return new GdDiagnosticCode(inline.Groups["name"].Value, where, false, null);
        }
    }

    /// <summary>The description in <paramref name="doc"/> (the text of the <c>##</c> lines), or null when it has none.</summary>
    public static DiagnosticDescription? Describe(IReadOnlyList<string> doc, string where, DiagnosticList diagnostics)
    {
        Severity? severity = null;
        StringBuilder? summary = null, fix = null, current = null;
        foreach (string line in doc)
        {
            if (severity is null && SeverityLine().Match(line) is { Success: true } start)
            {
                severity = Enum.Parse<Severity>(start.Groups["severity"].Value);
                current = summary = new StringBuilder(start.Groups["text"].Value);
            }
            else if (fix is null && line.StartsWith(FixPrefix, StringComparison.Ordinal))
                current = fix = new StringBuilder(line[FixPrefix.Length..].Trim());
            else if (current is not null && line.Length > 0)
                current.Append(current.Length > 0 ? " " : "").Append(line);
        }
        if (severity is null && fix is null) return null;
        if (severity is not { } level || summary is null || summary.Length == 0 || fix is null || fix.Length == 0)
        {
            diagnostics.Warn(BadDescription, where, "The description needs a severity line with text and a 'Fix:' line with text.");
            return null;
        }
        return new DiagnosticDescription(level, summary.ToString(), fix.ToString());
    }

    static List<string> DocLinesAbove(IReadOnlyList<string> lines, int index)
    {
        var doc = new List<string>();
        for (int i = index - 1; i >= 0; i--)
        {
            string trimmed = lines[i].Trim();
            if (!trimmed.StartsWith("##", StringComparison.Ordinal)) break;
            doc.Add(trimmed[2..].Trim());
        }
        doc.Reverse();
        return doc;
    }

    /// <summary>The line without its <c>#</c> comment (a <c>#</c> inside a string literal stays).</summary>
    static string CodePart(string line)
    {
        char quote = '\0';
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (quote != '\0')
            {
                if (c == '\\') i++;
                else if (c == quote) quote = '\0';
            }
            else if (c is '"' or '\'') quote = c;
            else if (c == '#') return line[..i];
        }
        return line;
    }

    [GeneratedRegex(@"^\s*const\s+\w+\s*(?::=|:\s*StringName\s*=)\s*&""(?<name>[a-z0-9_]+(?:\.[a-z0-9_]+)+)""\s*$")]
    private static partial Regex ConstDeclaration();

    [GeneratedRegex(@"&""(?<name>[a-z0-9_]+(?:\.[a-z0-9_]+)+)""")]
    private static partial Regex CodeLiteral();

    [GeneratedRegex(@"^(?<severity>Info|Warning|Error):\s*(?<text>.*)$")]
    private static partial Regex SeverityLine();
}
