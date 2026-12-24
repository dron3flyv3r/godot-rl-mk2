using Godot;
using GodotRL.Actions;
using GodotRL.Diagnostics;
using GodotRL.Discovery;

namespace GodotRL.Bridge;

/// <summary>
/// The action spec of a behavior from a scene's agents, without running the scene: what the editor traces the
/// behavior's network with, beside <see cref="Observations.DeclaredObservations"/>. Read through
/// <c>runtime/agents/action_declaration.gd</c>, which reads an agent's action set as its runtime does.
/// </summary>
internal static class DeclaredActions
{
    public static readonly DiagnosticCode Unread = new("action.unread", Severity.Error,
        "An agent's actions cannot be read in the editor: its script does not compile.",
        "Fix the errors the script editor shows for the agent's script.");

    /// <summary>How C# reaches the GDScript side and reads its answer.</summary>
    [GdMirror(Keys.Script, Member = "RLKeys")]
    public static class Keys
    {
        public const string Script = "res://addons/godot_rl/runtime/agents/action_declaration.gd";
        public const string OfAgent = "of_agent";
        public const string Problem = "problem";
        public const string Code = "code";
        public const string Path = "path";
        public const string Message = "message";
    }

    static Script? _declarations;

    /// <summary>
    /// The actions the first agent playing <paramref name="behavior"/> below <paramref name="root"/> declares; null
    /// when no agent plays it or its action set is wrong (the reason in <paramref name="diagnostics"/>).
    /// </summary>
    public static ActionSpec? ForBehavior(Node root, Resource behavior, DiagnosticList diagnostics)
    {
        foreach (var agent in BehaviorAgents.Below(root, behavior))
            return Of(agent, BehaviorAgents.PathOf(agent, root), diagnostics);
        return null;
    }

    static ActionSpec? Of(Node agent, string path, DiagnosticList diagnostics)
    {
        _declarations ??= GD.Load<Script>(Keys.Script);
        var answer = _declarations.Call(Keys.OfAgent, agent).AsGodotDictionary();
        if (answer.TryGetValue(Keys.Problem, out var problem))
        {
            var why = problem.AsGodotDictionary();
            diagnostics.Error(DiagnosticCode.Named(why[Keys.Code].AsString()), why[Keys.Path].AsString(), why[Keys.Message].AsString());
            return null;
        }
        if (!answer.ContainsKey(ActionBranchKeys.Branches))
        {
            diagnostics.Error(Unread, path, $"Agent '{agent.Name}': its script does not compile, so its actions cannot be read.");
            return null;
        }
        return ActionSpecDictionary.Read(answer, diagnostics);
    }
}
