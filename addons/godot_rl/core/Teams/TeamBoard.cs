using System;
using System.Collections.Generic;
using GodotRL.Data;
using GodotRL.Diagnostics;
using GodotRL.Training;

namespace GodotRL.Teams;

/// <summary>
/// Who plays with whom right now, over every trained behavior of a scene, and the frames of it that team algorithms learn
/// from. The scene's side tells it, in this order each tick:
/// <list type="number">
/// <item><see cref="Pay"/> and <see cref="Ended"/> for all that closed, then <see cref="NextOf"/> for each step that ended;</item>
/// <item><see cref="MatchOver"/> for each team whose match was reset;</item>
/// <item><see cref="Decides"/> for each agent that decides, then <see cref="Acted"/> with what it chose;</item>
/// <item><see cref="TickDone"/>.</item>
/// </list>
/// A frame is added for each tick in which a member of the team decides, or ends. A team lives until its match is over, also
/// while none of its members plays: one may hand over to another, or come back. An agent without a team is a team of one, for
/// as long as its episode.
/// </summary>
public sealed class TeamBoard
{
    public static readonly DiagnosticCode NoSlot = new("team.no_slot", Severity.Error,
        "More agents of one behavior play in a team than its team algorithm was built for, so the last one learns as if it had no team.",
        "Set Max Size on the RLTeam to the most members that ever play at once, or have them all in the scene from the start.");

    public static readonly DiagnosticCode UnknownBehavior = new("team.unknown_behavior", Severity.Error,
        "An agent joined a team during training, but the team's algorithm was not built for that agent's behavior, so its teammates learn without seeing it.",
        "Have at least one agent of every behavior that can join the team in it from the start; turn off Starts In Match on those that play later.");

    /// <summary>The team of an agent that has none.</summary>
    public const long NoTeam = 0;

    const int FramesPerDoubling = 64;

    readonly TeamRole[] _roles;
    readonly Dictionary<int, TeamMember>[] _members;
    readonly Stack<TeamMember>[] _spareMembers;
    readonly Dictionary<long, LiveTeam> _teams = new();
    readonly List<LiveTeam> _live = new();
    readonly List<LiveTeam> _unsettled = new();
    readonly Stack<LiveTeam> _spareTeams = new();
    readonly TeamFrameLog?[] _logs;
    readonly int[][] _roleOf;
    int _tick;

    /// <param name="roles">Every trained behavior of the scene.</param>
    public TeamBoard(IReadOnlyList<TeamRole> roles)
    {
        ArgumentNullException.ThrowIfNull(roles);
        _roles = [.. roles];
        _members = new Dictionary<int, TeamMember>[roles.Count];
        _spareMembers = new Stack<TeamMember>[roles.Count];
        _logs = new TeamFrameLog?[roles.Count];
        _roleOf = new int[roles.Count][];
        for (int r = 0; r < roles.Count; r++)
        {
            _members[r] = new Dictionary<int, TeamMember>();
            _spareMembers[r] = new Stack<TeamMember>();
            _roleOf[r] = [];
        }
    }

    /// <summary>Whether any algorithm learns from the teams; otherwise there is nothing to tell the board.</summary>
    public bool IsRecording { get; private set; }

    /// <summary>The index of a behavior's role; -1 when it was not trained from the start.</summary>
    public int RoleOf(string behavior) => Array.FindIndex(_roles, role => role.Behavior == behavior);

    /// <summary>Frames of the teams <paramref name="role"/> plays in go to <paramref name="log"/> from now on; null stops them.</summary>
    public void Record(int role, TeamFrameLog? log)
    {
        foreach (var team in _live) Drop(team, role);
        _logs[role] = log;
        IsRecording = Array.Exists(_logs, recorded => recorded is not null);
        if (log is null) return;
        _roleOf[role] = new int[log.Spec.Roles.Count];
        for (int r = 0; r < log.Spec.Roles.Count; r++) _roleOf[role][r] = RoleOf(log.Spec.Roles[r].Behavior);
    }

    /// <summary>A team was paid since the last tick. While none of its trained members plays, the payment gets a frame of its own, so it counts from when it came.</summary>
    public void Pay(long team, float amount)
    {
        if (!_teams.TryGetValue(team, out var live)) return;
        for (int r = 0; r < _logs.Length; r++)
        {
            if (_logs[r] is not { } log || live.Chains[r] is not { } chain) continue;
            if (live.Playing == 0 && IsDue(log, chain)) TickFrame(live, r, log);
            log.Frames.At(TeamSpec.Reward, chain.Last) += amount;
        }
    }

    /// <summary>The team's match was reset: it earns nothing more, and who decides for it next begins a new one.</summary>
    public void MatchOver(long team)
    {
        Settle();
        if (!_teams.TryGetValue(team, out var live)) return;
        for (int r = 0; r < _logs.Length; r++)
            if (_logs[r] is { } log && live.Chains[r] is not null && !live.StoppedInPlay) log.Frames.At(TeamSpec.Over, TickFrame(live, r, log)) = 1;
        for (int m = live.Members.Count - 1; m >= 0; m--) Release(live.Members[m]);
        Retire(live);
    }

    /// <summary>An agent's step ended its episode; <paramref name="final"/> is what it saw last.</summary>
    public void Ended(int role, int agent, StepOutcome outcome, ReadOnlySpan<float> final)
    {
        if (!_members[role].TryGetValue(agent, out var member) || !member.Plays) return;
        member.Plays = false;
        member.WasCutShort = outcome == StepOutcome.Truncated;
        if (member.WasCutShort) final.CopyTo(member.Observation);
        member.Team.Playing--;
        if (!member.Team.HasLeavers) _unsettled.Add(member.Team);
        member.Team.HasLeavers = true;
        member.Team.WasCutShort |= member.WasCutShort;
    }

    /// <summary>
    /// What follows an ended step for its agent: a truncated one goes on in thought from where it stopped; a terminated one
    /// leaves its team behind until the match is over. Ask after every <see cref="Ended"/> of the tick.
    /// </summary>
    public (int Frame, int Slot) NextOf(int role, int agent)
    {
        if (_logs[role] is not { } log || !_members[role].TryGetValue(agent, out var member) || member.Plays) return Nothing;
        var team = member.Team;
        if (member.WasCutShort) return (ClosingFrame(team, role, log), member.Slot);
        if (team.IsLone) return Nothing;
        bool allStopped = team.Playing == 0 && team.WasCutShort;
        return (allStopped ? ClosingFrame(team, role, log) : TickFrame(team, role, log), TeamColumns.None);
    }

    /// <summary>
    /// What <paramref name="role"/>'s teams do from now on is not to be learned from, as while an evaluation plays: their
    /// newest frames are the last known. Recording goes on with the next decision of one of its agents.
    /// </summary>
    public void BreakOff(int role)
    {
        Settle();
        foreach (var team in _live) Drop(team, role);
    }

    /// <summary>
    /// An agent decides, for <paramref name="team"/> (<see cref="NoTeam"/>: for itself). The frame is filled when the tick is
    /// done; its number and the agent's slot belong in the agent's row now.
    /// </summary>
    public (int Frame, int Slot) Decides(int role, int agent, long team, ReadOnlySpan<float> observation)
    {
        Settle();
        long key = team == NoTeam ? OwnTeamOf(role, agent) : team;
        var member = _members[role].TryGetValue(agent, out var known) ? known : null;
        if (member is not null && member.AskedFor != key)
        {
            Remove(role, agent, member);
            member = null;
        }
        member ??= Enter(role, agent, key);
        observation.CopyTo(member.Observation);
        member.Team.Decided = true;
        return _logs[role] is { } log ? (TickFrame(member.Team, role, log), member.Slot) : Nothing;
    }

    /// <summary>The action of an agent that decides this tick, as the game gets it.</summary>
    public void Acted(int role, int agent, ReadOnlySpan<float> action)
    {
        if (_members[role].TryGetValue(agent, out var member)) action.CopyTo(member.Action);
    }

    /// <summary>The agent is gone, or no longer trained: what its last step led to is not known.</summary>
    public void Left(int role, int agent)
    {
        if (_members[role].TryGetValue(agent, out var member)) Remove(role, agent, member);
    }

    /// <summary>Every agent decided and acted: the tick's frames are filled.</summary>
    public void TickDone()
    {
        Settle();
        foreach (var team in _live)
        {
            for (int r = 0; r < _logs.Length; r++)
                if (_logs[r] is { } log && (team.TickFrames[r] != TeamColumns.None || team.Decided && NeedsFrame(team, r, log)))
                    Fill(log, r, team, TickFrame(team, r, log), closing: false);
            team.Decided = false;
            Array.Fill(team.TickFrames, TeamColumns.None);
        }
        _tick++;
    }

    /// <summary>Those that ended leave their slots. Before the tick's first decision.</summary>
    void Settle()
    {
        if (_unsettled.Count == 0) return;
        foreach (var team in _unsettled)
        {
            if (!team.HasLeavers) continue;
            if (team.Playing == 0 && team.WasCutShort) StopInPlay(team);
            for (int r = 0; r < _logs.Length; r++)
                if (_logs[r] is { } log && team.ClosingFrames[r] != TeamColumns.None) Fill(log, r, team, team.ClosingFrames[r], closing: true);
            for (int m = team.Members.Count - 1; m >= 0; m--)
                if (!team.Members[m].Plays) Release(team.Members[m]);
            Array.Fill(team.ClosingFrames, TeamColumns.None);
            team.HasLeavers = team.WasCutShort = false;
            if (team.IsLone && team.Members.Count == 0) Retire(team);
        }
        _unsettled.Clear();
    }

    /// <summary>The last members were cut short: what the team did leads to where they stopped.</summary>
    void StopInPlay(LiveTeam team)
    {
        for (int r = 0; r < _logs.Length; r++)
        {
            if (_logs[r] is not { } log || team.Chains[r] is not { } chain) continue;
            int closing = ClosingFrame(team, r, log);
            if (closing <= chain.Last) continue;
            log.Frames.At(TeamSpec.Next, chain.Last) = closing;
            chain.Last = closing;
        }
        team.StoppedInPlay = true;
    }

    TeamMember Enter(int role, int agent, long key)
    {
        var team = TeamOf(key);
        int slot = FreeSlot(team, role);
        if (slot < 0)
        {
            RLLog.ErrorOnce(NoSlot, $"A team has more than {_roles[role].Slots} agents of '{_roles[role].Behavior}' playing.", _roles[role].Behavior);
            team = TeamOf(OwnTeamOf(role, agent));
            slot = 0;
        }
        var member = _spareMembers[role].TryPop(out var spare) ? spare : new TeamMember(_roles[role]);
        member.Join(role, agent, key, team, slot);
        _members[role].Add(agent, member);
        team.Members.Add(member);
        team.Playing++;
        team.StoppedInPlay = false;
        foreach (var mate in team.Members)
        {
            ReportUnknown(role, mate.Role);
            ReportUnknown(mate.Role, role);
        }
        return member;
    }

    void ReportUnknown(int learner, int mate)
    {
        if (_logs[learner] is null || Array.IndexOf(_roleOf[learner], mate) >= 0) return;
        RLLog.ErrorOnce(UnknownBehavior, $"An agent of '{_roles[mate].Behavior}' plays in a team with '{_roles[learner].Behavior}', which was not known when training began.",
            _roles[learner].Behavior + "/" + _roles[mate].Behavior);
    }

    /// <summary>Out of its team mid-episode.</summary>
    void Remove(int role, int agent, TeamMember member)
    {
        var team = member.Team;
        if (member.Plays) team.Playing--;
        Release(member);
        if (team.IsLone) Retire(team);
    }

    void Release(TeamMember member)
    {
        member.Team.Members.Remove(member);
        _members[member.Role].Remove(member.Agent);
        _spareMembers[member.Role].Push(member);
    }

    LiveTeam TeamOf(long key)
    {
        if (_teams.TryGetValue(key, out var team)) return team;
        team = _spareTeams.TryPop(out var spare) ? spare : new LiveTeam(_roles.Length);
        team.Key = key;
        _teams.Add(key, team);
        team.Index = _live.Count;
        _live.Add(team);
        return team;
    }

    void Retire(LiveTeam team)
    {
        for (int r = 0; r < _logs.Length; r++) Drop(team, r);
        _teams.Remove(team.Key);
        _live[team.Index] = _live[^1];
        _live[team.Index].Index = team.Index;
        _live.RemoveAt(_live.Count - 1);
        team.Reset();
        _spareTeams.Push(team);
    }

    void Drop(LiveTeam team, int role)
    {
        if (team.Chains[role] is { } chain) _logs[role]?.Forget(chain);
        team.Chains[role] = null;
    }

    int FreeSlot(LiveTeam team, int role)
    {
        for (int slot = 0; slot < _roles[role].Slots; slot++)
        {
            bool isTaken = false;
            foreach (var member in team.Members) isTaken |= member.Role == role && member.Slot == slot;
            if (!isTaken) return slot;
        }
        return -1;
    }

    /// <summary>The frame of this tick, the next one of the team's chain.</summary>
    int TickFrame(LiveTeam team, int role, TeamFrameLog log)
    {
        if (team.TickFrames[role] != TeamColumns.None) return team.TickFrames[role];
        int frame = log.Add(_tick);
        if (team.Chains[role] is { } chain)
        {
            log.Frames.At(TeamSpec.Next, chain.Last) = frame;
            chain.Last = frame;
        }
        else
        {
            team.Chains[role] = log.Follow(frame);
            team.Chains[role]!.OwnTick = _tick;
        }
        return team.TickFrames[role] = frame;
    }

    /// <summary>Where members were cut short, with what they saw last. Beside the chain: the team may play on without them.</summary>
    int ClosingFrame(LiveTeam team, int role, TeamFrameLog log)
    {
        if (team.ClosingFrames[role] == TeamColumns.None) team.ClosingFrames[role] = log.Add(_tick);
        return team.ClosingFrames[role];
    }

    /// <summary>
    /// A role's log follows a team once one of its own members played there, and then to the match's end. While only others
    /// play, it needs fewer frames the longer that takes, so a long match does not fill the memory.
    /// </summary>
    bool NeedsFrame(LiveTeam team, int role, TeamFrameLog log)
    {
        bool playsItself = false;
        foreach (var member in team.Members) playsItself |= member.Role == role;
        if (team.Chains[role] is not { } chain) return playsItself;
        if (playsItself) chain.OwnTick = _tick;
        return IsDue(log, chain);
    }

    /// <summary>Whether enough time passed since the newest frame: a small share of the time since an own member played.</summary>
    bool IsDue(TeamFrameLog log, TeamChain chain) =>
        _tick - log.Frames.At(TeamSpec.Tick, chain.Last) >= (_tick - chain.OwnTick) / FramesPerDoubling;

    /// <summary>Everyone who plays into the frame; into a closing one, those cut short too.</summary>
    void Fill(TeamFrameLog log, int role, LiveTeam team, int frame, bool closing)
    {
        var spec = log.Spec;
        for (int r = 0; r < spec.Roles.Count; r++)
        {
            var observations = log.Frames.Row(spec.Observations(r), frame);
            var actions = log.Frames.Row(spec.Actions(r), frame);
            var plays = log.Frames.Row(spec.Plays(r), frame);
            foreach (var member in team.Members)
            {
                if (member.Role != _roleOf[role][r] || !(member.Plays || closing && member.WasCutShort)) continue;
                member.Observation.CopyTo(observations[(member.Slot * member.Observation.Length)..]);
                member.Action.CopyTo(actions[(member.Slot * member.Action.Length)..]);
                plays[member.Slot] = 1;
            }
        }
    }

    static readonly (int, int) Nothing = (TeamColumns.None, TeamColumns.None);

    /// <summary>A key no node has: instance ids are not negative in their upper bits this way.</summary>
    static long OwnTeamOf(int role, int agent) => -1L - (((long)role << 32) | (uint)agent);
}
