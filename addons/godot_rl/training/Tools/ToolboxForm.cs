using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Godot.Collections;
using GodotRL.Diagnostics;
using GodotRL.Discovery;

namespace GodotRL.Tools;

/// <summary>The toolbox as the editor lists it (<see cref="ToolBridge.Keys"/>): every tool of the catalog, and what is wrong with any that is not in it.</summary>
static class ToolboxForm
{
    const string FromTheProject = "project";

    public static Dictionary Of(ToolSubject subject)
    {
        var missing = new System.Collections.Generic.Dictionary<ToolInputKind, string>();
        var tools = from tool in Catalog<RLToolKind>.All
                    orderby tool.Group.Order, tool.Group.Label, tool.IsBuiltin descending, tool.Label
                    select (Variant)Tool(tool, FirstMissing(tool, subject, missing));
        return new Dictionary
        {
            [ToolBridge.Keys.Tools] = new Godot.Collections.Array(tools),
            [ToolBridge.Keys.Problems] = EditorProblems.Of(Problems()),
        };
    }

    static Dictionary Tool(RLToolKind tool, string missing) => new()
    {
        [ToolBridge.Keys.Id] = tool.Id,
        [ToolBridge.Keys.Name] = tool.Label,
        [ToolBridge.Keys.Summary] = tool.Summary,
        [ToolBridge.Keys.Group] = tool.Group.Id,
        [ToolBridge.Keys.GroupLabel] = tool.Group.Label,
        [ToolBridge.Keys.Missing] = missing,
        [ToolBridge.Keys.Source] = SourceOf(tool),
        [ToolBridge.Keys.RunChart] = tool.ToolType.IsDefined(typeof(RunChartAttribute), inherit: false),
    };

    /// <param name="known">The reasons already looked up, "" for a kind with something to offer: many tools want the same kind.</param>
    static string FirstMissing(RLToolKind tool, ToolSubject subject, System.Collections.Generic.Dictionary<ToolInputKind, string> known)
    {
        foreach (var input in tool.Schema.Inputs.Where(input => !input.IsOptional))
        {
            if (!known.TryGetValue(input.Kind, out string? reason)) known[input.Kind] = reason = ReasonOf(input.Kind, subject);
            if (reason.Length > 0) return reason;
        }
        return "";
    }

    /// <summary>A kind that throws is the open page's to explain, so its tool stays open to a click.</summary>
    static string ReasonOf(ToolInputKind kind, ToolSubject subject)
    {
        try { return kind.Candidates(subject).Count > 0 ? "" : kind.NoneReason(subject); }
        catch (Exception) { return ""; }
    }

    static string SourceOf(RLToolKind tool) =>
        tool.IsBuiltin ? "" : tool.ToolType.Assembly == typeof(ToolBridge).Assembly ? FromTheProject : tool.ToolType.Assembly.GetName().Name ?? "";

    static IEnumerable<Diagnostic> Problems() =>
        [.. Catalog<RLToolKind>.Problems.All, .. Catalog<ToolInputKind>.Problems.All, .. Catalog<ToolOptionKind>.Problems.All, .. Catalog<ToolGroup>.Problems.All, .. OwnViews.Current.Problems];
}
