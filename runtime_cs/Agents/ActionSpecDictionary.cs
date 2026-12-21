using System.Text.Json;
using Godot;
using GodotRL.Actions;
using GodotRL.Diagnostics;

namespace GodotRL.Bridge;

/// <summary>
/// An <see cref="ActionSpec"/> from the Dictionary form GDScript hands C# (<see cref="ActionBranchKeys"/>): an agent
/// core's <c>action_spec()</c> (what it acts with) and an agent's action declaration (what it declares, in the editor).
/// </summary>
internal static class ActionSpecDictionary
{
    public static ActionSpec Read(Godot.Collections.Dictionary spec, DiagnosticList diagnostics)
    {
        using var json = JsonDocument.Parse(Json.Stringify(spec[ActionBranchKeys.Branches]));
        return ActionSpec.ReadJson(json.RootElement, diagnostics);
    }
}
