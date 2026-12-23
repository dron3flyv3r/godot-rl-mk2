using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using GodotRL.SelfPlay;

namespace GodotRL.Bridge;

/// <summary>The externally decided agents that decide this tick: observations and masks concatenated in agent order.</summary>
internal sealed class DecisionRequests
{
    public List<int> Agents { get; } = new();
    public List<float> Observations { get; } = new();
    public List<byte> Masks { get; } = new();
    /// <summary>One per agent: its team's instance id, or <see cref="Teams.TeamBoard.NoTeam"/>.</summary>
    public List<long> Teams { get; } = new();
    /// <summary>The teams whose match was reset since the last decisions.</summary>
    public List<long> OverTeams { get; } = new();

    /// <summary>The environments that began a match since the last decisions.</summary>
    public List<MatchStart> Matches { get; } = new();
    /// <summary>How the sides of the matches before those were placed (<see cref="PlacesOf"/>).</summary>
    public List<SidePlace> Places { get; } = new();

    /// <summary>Who is there in the matches that begin (<see cref="MembersOf"/>).</summary>
    public List<SideMember> Members { get; } = new();

    public ReadOnlySpan<SidePlace> PlacesOf(in MatchStart match) => CollectionsMarshal.AsSpan(Places).Slice(match.FirstPlace, match.Sides);
    public ReadOnlySpan<SideMember> MembersOf(in MatchStart match) => CollectionsMarshal.AsSpan(Members).Slice(match.FirstMember, match.Members);

    public void Clear()
    {
        Matches.Clear();
        Places.Clear();
        Members.Clear();
        Agents.Clear();
        Observations.Clear();
        Masks.Clear();
        Teams.Clear();
        OverTeams.Clear();
    }
}
