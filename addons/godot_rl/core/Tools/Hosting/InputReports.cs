using System.Collections.Generic;
using System.Linq;
using GodotRL.Diagnostics;

namespace GodotRL.Tools;

/// <summary>Reads what a tool's inputs report, each problem once: loading writes to these lists, and a service goes on writing while the tool uses it.</summary>
sealed class InputReports(IEnumerable<DiagnosticList> lists)
{
    readonly DiagnosticList[] _lists = [.. lists];
    readonly Dictionary<DiagnosticList, int> _read = [];

    public IReadOnlyList<Diagnostic> TakeNew()
    {
        var found = new List<Diagnostic>();
        foreach (var list in _lists)
        {
            found.AddRange(list.All.Skip(_read.GetValueOrDefault(list)));
            _read[list] = list.All.Count;
        }
        return found.Distinct().ToArray();
    }
}
