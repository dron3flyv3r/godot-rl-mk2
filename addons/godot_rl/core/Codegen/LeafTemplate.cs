using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using GodotRL.Diagnostics;

namespace GodotRL.Codegen;

/// <summary>
/// One family of leaves written once: a <c>.gd.template</c> or <c>.cs.template</c> file whose first lines declare its
/// variants and whose rest is the shared text.
/// <code>
/// #leaf RLAgent extends Node
/// #leaf RLAgent2D extends Node2D
/// #leaf RLAgent3D extends Node3D vector=Vector3
/// class_name {{class}}
/// extends {{base}}
/// </code>
/// Each variant names its class and base and may add <c>key=value</c> pairs; every variant declares the same keys,
/// and the text uses no placeholder a variant does not fill. The variants differ only in what the placeholders hold.
/// </summary>
public sealed partial class LeafTemplate
{
    public const string VariantPrefix = "#leaf ";
    public const string ClassKey = "class";
    public const string BaseKey = "base";

    public static readonly DiagnosticCode WithoutLeaves = new("codegen.template_without_leaves", Severity.Error,
        "A leaf template has no '#leaf' lines.",
        "Start the template with one '#leaf <Class> extends <Base>' line per variant.");
    public static readonly DiagnosticCode BadLeafLine = new("codegen.bad_leaf_line", Severity.Error,
        "A leaf template has a '#leaf' line that cannot be read.",
        "Write it as '#leaf <Class> extends <Base> [key=value ...]'.");
    public static readonly DiagnosticCode KeysDiffer = new("codegen.leaf_keys_differ", Severity.Error,
        "The variants of a leaf template set different keys.",
        "Give every '#leaf' line of the template the same keys.");
    public static readonly DiagnosticCode UnknownPlaceholder = new("codegen.unknown_placeholder", Severity.Error,
        "A leaf template uses a placeholder no '#leaf' line fills.",
        "Add the key to every '#leaf' line, or remove the placeholder.");

    LeafTemplate(string path, IReadOnlyList<LeafVariant> variants, string text)
    {
        Path = path;
        Variants = variants;
        Text = text;
    }

    /// <summary>The template's project-relative path.</summary>
    public string Path { get; }
    public IReadOnlyList<LeafVariant> Variants { get; }
    /// <summary>The shared text, variant lines removed, <c>\n</c> line ends.</summary>
    public string Text { get; }
    public bool IsGdScript => Path.EndsWith(".gd.template", StringComparison.Ordinal);

    /// <summary>The template in <paramref name="source"/>; null when it is unusable (each reason is a diagnostic under <paramref name="path"/>).</summary>
    public static LeafTemplate? Parse(string path, string source, DiagnosticList diagnostics)
    {
        var problems = new DiagnosticList();
        var lines = source.Replace("\r\n", "\n").Split('\n');
        var variants = new List<LeafVariant>();
        int first = 0;
        for (; first < lines.Length && lines[first].StartsWith(VariantPrefix, StringComparison.Ordinal); first++)
        {
            if (ParseVariant(lines[first][VariantPrefix.Length..]) is { } variant) variants.Add(variant);
            else problems.Error(BadLeafLine, $"{path}:{first + 1}", $"'{lines[first]}' is not '{VariantPrefix}<Class> extends <Base> [key=value ...]'.");
        }
        if (variants.Count == 0 && !problems.HasErrors)
            problems.Error(WithoutLeaves, path, $"A template starts with one '{VariantPrefix}<Class> extends <Base>' line per variant.");
        string text = string.Join('\n', lines[first..]);
        foreach (var variant in variants.Skip(1))
            if (!variant.Values.Keys.Order().SequenceEqual(variants[0].Values.Keys.Order()))
                problems.Error(KeysDiffer, path, $"{variant.ClassName} declares {Keys(variant)}, {variants[0].ClassName} declares {Keys(variants[0])}.");
        if (variants.Count > 0)
            foreach (var name in Placeholders(text).Where(n => !variants[0].Values.ContainsKey(n)).Distinct())
                problems.Error(UnknownPlaceholder, path, $"No variant fills {{{{{name}}}}}.");
        diagnostics.AddRange(problems);
        return problems.HasErrors ? null : new LeafTemplate(path, variants, text);
    }

    /// <summary>The variant's file text: the generated-file header, then the shared text with its placeholders filled.</summary>
    public string Render(LeafVariant variant)
    {
        var b = new StringBuilder(IsGdScript ? GeneratedFile.GdHeader : GeneratedFile.CsHeader).Append('\n');
        b.Append(PlaceholderPattern().Replace(Text, m => variant.Values[m.Groups[1].Value]));
        return b.ToString();
    }

    static LeafVariant? ParseVariant(string declaration)
    {
        var words = declaration.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length < 3 || words[1] != "extends" || !IsIdentifier(words[0]) || !IsIdentifier(words[2])) return null;
        var values = new SortedDictionary<string, string>(StringComparer.Ordinal) { [ClassKey] = words[0], [BaseKey] = words[2] };
        foreach (var pair in words.Skip(3))
        {
            int equals = pair.IndexOf('=');
            if (equals <= 0 || !IsIdentifier(pair[..equals]) || !values.TryAdd(pair[..equals], pair[(equals + 1)..])) return null;
        }
        return new LeafVariant(values);
    }

    static IEnumerable<string> Placeholders(string text) => PlaceholderPattern().Matches(text).Select(m => m.Groups[1].Value);

    static bool IsIdentifier(string word) => IdentifierPattern().IsMatch(word);

    static string Keys(LeafVariant variant) => string.Join(", ", variant.Values.Keys);

    [GeneratedRegex(@"\{\{([A-Za-z_][A-Za-z0-9_]*)\}\}")]
    private static partial Regex PlaceholderPattern();

    [GeneratedRegex(@"^[A-Za-z_][A-Za-z0-9_]*$")]
    private static partial Regex IdentifierPattern();
}
