using Godot;

namespace GodotRL.Bridge;

/// <summary>The <c>RLTeam</c> an agent plays for: its instance id and its Max Size (0: no limit).</summary>
internal readonly record struct SceneTeam(ulong Id, int MaxSize)
{
    /// <summary>Null when the agent is its own side.</summary>
    public static SceneTeam? Of(Node agent)
    {
        var core = agent.Call(RLContract.Agent.Core).AsGodotObject();
        if (core?.Call(RLContract.Core.Team).AsGodotObject() is not Node team) return null;
        return new SceneTeam(team.GetInstanceId(), team.Call(RLContract.Team.Core).AsGodotObject().Get(RLContract.Team.MaxSize).AsInt32());
    }
}
