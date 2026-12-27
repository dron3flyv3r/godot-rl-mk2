using System.Collections.Generic;
using GodotRL.Diagnostics;
using GodotRL.Discovery;

namespace GodotRL.Tools;

/// <summary>What is wrong with the tools and with the inputs, options, groups and methods they are made of: all a toolbox leaves out, and why.</summary>
public static class ToolboxProblems
{
    public static IReadOnlyList<Diagnostic> All =>
        [.. Catalog<RLToolKind>.Problems.All, .. Catalog<ToolInputKind>.Problems.All, .. Catalog<ToolOptionKind>.Problems.All, .. Catalog<ToolGroup>.Problems.All,
         .. Catalog<AttributionMethod>.Problems.All];
}
