using System;
using System.Collections.Generic;

namespace GodotRL.Teams;

/// <summary>One team somebody plays for now. The arrays have an entry for every behavior whose algorithm may record it.</summary>
internal sealed class LiveTeam
{
    public LiveTeam(int roles)
    {
        Chains = new TeamChain?[roles];
        TickFrames = new int[roles];
        ClosingFrames = new int[roles];
        Reset();
    }

    public long Key { get; set; }
    /// <summary>An agent that plays for itself.</summary>
    public bool IsLone => Key < 0;
    /// <summary>Its place in the board's list.</summary>
    public int Index { get; set; }
    /// <summary>Those that play, and until the tick settles those that just ended.</summary>
    public List<TeamMember> Members { get; } = new();
    public int Playing { get; set; }
    /// <summary>A member decided this tick.</summary>
    public bool Decided { get; set; }
    /// <summary>Members ended this tick.</summary>
    public bool HasLeavers { get; set; }
    /// <summary>One of them was cut short, so the team's story did not end there.</summary>
    public bool WasCutShort { get; set; }
    /// <summary>Nobody plays, and the newest frame shows those that were cut short.</summary>
    public bool StoppedInPlay { get; set; }
    public TeamChain?[] Chains { get; }
    public int[] TickFrames { get; }
    public int[] ClosingFrames { get; }

    public void Reset()
    {
        Members.Clear();
        Playing = 0;
        Decided = HasLeavers = WasCutShort = StoppedInPlay = false;
        Array.Clear(Chains);
        Array.Fill(TickFrames, TeamColumns.None);
        Array.Fill(ClosingFrames, TeamColumns.None);
    }
}

/// <summary>One agent in a team: its slot, and what it saw and did last.</summary>
internal sealed class TeamMember(TeamRole role)
{
    public int Role { get; private set; }
    public int Agent { get; private set; }
    /// <summary>The team it named; it plays for itself instead when that one had no slot left.</summary>
    public long AskedFor { get; private set; }
    public LiveTeam Team { get; private set; } = null!;
    public int Slot { get; private set; }
    public bool Plays { get; set; }
    public bool WasCutShort { get; set; }
    public float[] Observation { get; } = new float[role.Observation.TotalSize];
    public float[] Action { get; } = new float[role.Actions.ValueSize];

    public void Join(int role, int agent, long askedFor, LiveTeam team, int slot)
    {
        (Role, Agent, AskedFor, Team, Slot) = (role, agent, askedFor, team, slot);
        Plays = true;
        WasCutShort = false;
        Array.Clear(Action);
    }
}
