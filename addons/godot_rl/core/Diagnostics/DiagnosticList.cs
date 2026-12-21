using System.Collections.Generic;
using System.Text.Json;

namespace GodotRL.Diagnostics;

/// <summary>Collects problems instead of throwing them one at a time.</summary>
public sealed class DiagnosticList
{
    readonly List<Diagnostic> _items;
    readonly string _prefix;

    public DiagnosticList() : this(new List<Diagnostic>(), "") { }

    DiagnosticList(List<Diagnostic> items, string prefix)
    {
        _items = items;
        _prefix = prefix;
    }

    public IReadOnlyList<Diagnostic> All => _items;

    public bool HasErrors
    {
        get
        {
            foreach (var d in _items)
                if (d.Severity == Severity.Error) return true;
            return false;
        }
    }

    public void Error(DiagnosticCode code, string path, string message) => Add(new Diagnostic(Severity.Error, code, path, message));
    public void Warn(DiagnosticCode code, string path, string message) => Add(new Diagnostic(Severity.Warning, code, path, message));
    public void Info(DiagnosticCode code, string path, string message) => Add(new Diagnostic(Severity.Info, code, path, message));

    public void Add(Diagnostic diagnostic) =>
        _items.Add(_prefix.Length == 0 ? diagnostic : diagnostic with { Path = Join(_prefix, diagnostic.Path) });

    /// <summary>Adds every diagnostic of <paramref name="other"/>; a list (or a view of it) adds nothing to itself, which already holds them.</summary>
    public void AddRange(DiagnosticList other)
    {
        if (ReferenceEquals(other._items, _items)) return;
        foreach (var d in other.All) Add(d);
    }

    /// <summary>A view that writes into this list with <paramref name="pathPrefix"/> before every path.</summary>
    public DiagnosticList Under(string pathPrefix) => new(_items, Join(_prefix, pathPrefix));

    public void ThrowIfErrors()
    {
        if (HasErrors) throw new DiagnosticException(this);
    }

    public void WriteJson(Utf8JsonWriter w)
    {
        w.WriteStartArray();
        foreach (var d in _items)
        {
            w.WriteStartObject();
            w.WriteString("severity", d.Severity.ToString().ToLowerInvariant());
            w.WriteString("code", d.Code.Name);
            w.WriteString("path", d.Path);
            w.WriteString("message", d.Message);
            w.WriteEndObject();
        }
        w.WriteEndArray();
    }

    public override string ToString() => string.Join("\n", _items);

    static string Join(string prefix, string path) =>
        prefix.Length == 0 ? path : path.Length == 0 ? prefix : prefix + "." + path;
}
