using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Godot;
using GodotRL.Bridge;
using GodotRL.Diagnostics;

namespace GodotRL.Academy;

/// <summary>
/// Tells a run that trains nothing why: once the scene has run <see cref="WaitTicks"/> physics ticks (or a scene check
/// ends sooner) and none of its agents has a behavior in Train mode, <see cref="NoTrainingAgents"/> names the agents
/// without a behavior and those whose behavior plays (Inference or Heuristic) instead. Reported once, as a warning: the
/// run goes on waiting, and agents that join later still train. A scene check without any agent is left to its own
/// <c>scene.no_agents</c>.
/// </summary>
internal sealed class TrainingAgentsCheck(bool isSceneCheck)
{
    public static readonly DiagnosticCode NoTrainingAgents = new("academy.no_training_agents", Severity.Warning,
        "The training scene has run for a moment, but none of its agents has a behavior in Train mode, so nothing trains and the run waits.",
        "Give each agent that should learn a Behavior (New RLBehavior, or a saved behavior file) whose Mode is Train; the message names the agents. Agents that join later still train.");

    /// <summary>Two seconds of game time at the default 60 physics ticks per second.</summary>
    public const int WaitTicks = 120;
    const int Named = 5;

    readonly List<string> _withoutBehavior = new();
    readonly List<string> _playing = new();
    bool _done;

    /// <summary>After every scan of the agents under <paramref name="academy"/>'s parent: checks once, at the tick the wait ends.</summary>
    public void Tick(int ticks, IReadOnlyList<IAgent> agents, Node academy, DiagnosticList diagnostics)
    {
        if (ticks >= WaitTicks) Check(ticks, agents, academy, diagnostics);
    }

    /// <summary>Checks now, once per run: a scene check that ends before the wait does. Reported at the Academy.</summary>
    public void Check(int ticks, IReadOnlyList<IAgent> agents, Node academy, DiagnosticList diagnostics)
    {
        if (_done) return;
        _done = true;
        if (agents.Count == 0 && isSceneCheck) return;
        var root = academy.GetParent() ?? academy;
        _withoutBehavior.Clear();
        _playing.Clear();
        foreach (var agent in agents)
        {
            if (agent.Behavior is not { } behavior) _withoutBehavior.Add(PathOf(agent, root));
            else if (behavior.Mode == BehaviorMode.Train) return;
            else _playing.Add($"{PathOf(agent, root)} ({behavior.Mode})");
        }
        diagnostics.Warn(NoTrainingAgents, academy.Name, Describe(ticks, agents.Count));
    }

    string Describe(int ticks, int agents)
    {
        string waits = isSceneCheck ? "a training run of this scene would wait" : "the run waits";
        string head = string.Create(CultureInfo.InvariantCulture, $"No agent trains after {ticks} physics ticks, so {waits}");
        if (agents == 0) return head + ": the scene has no agent yet.";
        var parts = new List<string>();
        if (_withoutBehavior.Count > 0) parts.Add(Listed(_withoutBehavior, "without a behavior"));
        if (_playing.Count > 0) parts.Add(Listed(_playing, "whose behavior does not train"));
        return $"{head}: {string.Join("; ", parts)}.";
    }

    /// <summary>"2 agents without a behavior: Arena/Agent, Arena2/Agent", naming at most <see cref="Named"/>.</summary>
    static string Listed(List<string> agents, string what)
    {
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"{agents.Count} {(agents.Count == 1 ? "agent" : "agents")} {what}: ");
        text.AppendJoin(", ", agents.GetRange(0, System.Math.Min(agents.Count, Named)));
        if (agents.Count > Named) text.Append(CultureInfo.InvariantCulture, $" and {agents.Count - Named} more");
        return text.ToString();
    }

    static string PathOf(IAgent agent, Node root) => root.GetPathTo(agent.Body).ToString();
}
