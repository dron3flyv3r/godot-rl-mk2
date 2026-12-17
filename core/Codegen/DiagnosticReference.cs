using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using GodotRL.Diagnostics;
using GodotRL.Keys;

namespace GodotRL.Codegen;

/// <summary>
/// Every diagnostic code of the plugin with its severity, what it means and how to fix it, as a guide section
/// (<c>&lt;!-- generated: diagnostics --&gt;</c>). The codes are found, not listed: the C# codes the plugin declares
/// (<see cref="KeyIndex"/>) and the GDScript codes its scripts declare (<see cref="GdDiagnosticScan"/>). Each code is
/// described once, where it is declared; a GDScript constant that repeats a C# code needs no description of its own.
/// </summary>
public sealed class DiagnosticReference : DocSection
{
    public static readonly DiagnosticCode Undescribed = new("codegen.undescribed_diagnostic", Severity.Warning,
        "A diagnostic code of the plugin has no description, so the guide cannot say what it means or how to fix it.",
        "Declare it with a description: in C# pass the severity, summary and fix to its DiagnosticCode; in GDScript put "
        + "'## Error: …' and '## Fix: …' lines above its const (a code reported inline needs a const first).");
    public static readonly DiagnosticCode DescribedTwice = new("codegen.diagnostic_described_twice", Severity.Warning,
        "Two declarations of one diagnostic code each carry a description, so they can disagree.",
        "Keep the description on one declaration (the C# one when there is one) and remove it from the others.");

    public override string Id => "diagnostics";

    public override string Render(string projectRoot, DiagnosticList diagnostics) => Markdown(Collect(projectRoot, diagnostics));

    /// <summary>Every described code, by name; the codes without a description, or with two, are reported.</summary>
    public static IReadOnlyList<DiagnosticEntry> Collect(string projectRoot, DiagnosticList diagnostics) =>
        Collect(KeyIndex.Declared<DiagnosticCode>().Where(KeyIndex.IsBuiltin), GdDiagnosticScan.Find(projectRoot, diagnostics), diagnostics);

    public static IReadOnlyList<DiagnosticEntry> Collect(IEnumerable<DiagnosticCode> csharpCodes, IReadOnlyList<GdDiagnosticCode> gdCodes,
        DiagnosticList diagnostics)
    {
        var described = new SortedDictionary<string, DiagnosticDescription>(StringComparer.Ordinal);
        foreach (var code in csharpCodes)
        {
            if (code.Description is { } description) described[code.Name] = description;
            else diagnostics.Warn(Undescribed, code.Name, "The C# code is declared without a description.");
        }
        foreach (var gd in gdCodes.Where(c => c.Description is not null))
        {
            if (!described.TryAdd(gd.Name, gd.Description!))
                diagnostics.Warn(DescribedTwice, gd.Where, $"'{gd.Name}' is described where it is first declared already.");
        }
        var declared = gdCodes.Where(c => c.IsDeclaration).Select(c => c.Name).ToHashSet(StringComparer.Ordinal);
        foreach (var gd in gdCodes.Where(c => !described.ContainsKey(c.Name)))
        {
            if (gd.IsDeclaration)
                diagnostics.Warn(Undescribed, gd.Where, $"'{gd.Name}' has no '## Error: …' and '## Fix: …' lines above it.");
            else if (!declared.Contains(gd.Name))
                diagnostics.Warn(Undescribed, gd.Where, $"'{gd.Name}' is reported inline; declare it as a const with its description.");
        }
        return described.Select(pair => new DiagnosticEntry(pair.Key, pair.Value)).ToArray();
    }

    /// <summary>The section: a line of links to the areas, then per area a table of its codes.</summary>
    public static string Markdown(IReadOnlyList<DiagnosticEntry> entries)
    {
        var areas = entries.GroupBy(e => e.Area, StringComparer.Ordinal).ToArray();
        var b = new StringBuilder();
        b.Append(string.Join(" · ", areas.Select(a => $"[{a.Key}](#{a.Key})"))).Append('\n');
        foreach (var area in areas)
        {
            b.Append('\n').Append("### ").Append(area.Key).Append("\n\n");
            b.Append("| Code | Severity | What it means | How to fix |\n");
            b.Append("|---|---|---|---|\n");
            foreach (var entry in area)
                b.Append("| `").Append(entry.Name).Append("` | ").Append(entry.Description.Severity).Append(" | ")
                    .Append(Cell(entry.Description.Summary)).Append(" | ").Append(Cell(entry.Description.Fix)).Append(" |\n");
        }
        return b.ToString();
    }

    static string Cell(string text) => text.Replace("|", "\\|").Replace('\n', ' ');
}
