using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.Actions;
using GodotRL.Bridge;
using GodotRL.Diagnostics;
using GodotRL.Teams;

namespace GodotRL.Academy;

/// <summary>
/// Which behaviors of the scene play in one team, and how many of each at once, as its <c>RLTeam</c>s stand when training
/// begins: the most members Max Size allows, else those the scene has. Every process of a run plans the same scene, so
/// they agree on the frames they exchange.
/// </summary>
internal sealed class TeamPlan
{
    readonly Dictionary<string, TeamSpec> _specs = new();

    TeamPlan(IReadOnlyList<TeamRole> roles, IReadOnlyList<HashSet<string>> teams)
    {
        Board = new TeamBoard(roles);
        foreach (var role in roles)
        {
            var together = roles.Where(mate => mate == role || teams.Any(team => team.Contains(role.Behavior) && team.Contains(mate.Behavior))).ToArray();
            _specs[role.Behavior] = new TeamSpec(together, Array.IndexOf(together, role));
        }
    }

    public TeamBoard Board { get; }

    /// <summary>The teams of a behavior that trained from the start; null for one that came later, whose agents each play for themselves.</summary>
    public TeamSpec? SpecFor(string behavior) => _specs.GetValueOrDefault(behavior);

    public TeamSeat? SeatOf(string behavior) => Board.RoleOf(behavior) is var role and >= 0 ? new TeamSeat(Board, role) : null;

    public static TeamPlan Of(IReadOnlyList<BehaviorPlan> plans)
    {
        var teams = new Dictionary<ulong, HashSet<string>>();
        var roles = new List<TeamRole>();
        foreach (var plan in plans)
        {
            var members = new Dictionary<ulong, int>();
            int slots = 1;
            foreach (var agent in plan.Agents)
            {
                if (SceneTeam.Of(agent.Body) is not { } team) continue;
                members[team.Id] = members.GetValueOrDefault(team.Id) + 1;
                slots = Math.Max(slots, team.MaxSize > 0 ? team.MaxSize : members[team.Id]);
                if (!teams.TryGetValue(team.Id, out var behaviors)) teams[team.Id] = behaviors = new HashSet<string>();
                behaviors.Add(plan.Name);
            }
            var first = plan.Agents[0];
            if (first.Observation.TotalSize == 0) continue;
            roles.Add(new TeamRole(plan.Name, first.Observation, first.Actions.ResolveHeads(HeadCaps.None, new DiagnosticList()).Layout, slots));
        }
        return new TeamPlan(roles, teams.Values.ToArray());
    }
}
