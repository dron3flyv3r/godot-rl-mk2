using System;
using System.Collections.Generic;
using System.Globalization;
using GodotRL.Data;
using GodotRL.Keys;

namespace GodotRL.Teams;

/// <summary>
/// The teams one behavior plays in: a role for every trained behavior that shares a team with it, its own among them, and
/// the table layout of their frames (<see cref="Frames"/>). Members of a role take its slots; an empty slot is zeros.
/// </summary>
public sealed class TeamSpec
{
    /// <summary>The physics tick of the frame.</summary>
    public static readonly StepColumn<int> Tick = new("team/tick");
    /// <summary>The same team's next frame; <see cref="TeamColumns.None"/> while it is not known, or when the team is over.</summary>
    public static readonly StepColumn<int> Next = new("team/next");
    /// <summary>1 when the match was over at this frame: the team earns its <see cref="Reward"/> and nothing after it.</summary>
    public static readonly StepColumn<byte> Over = new("team/over");
    /// <summary>What the team was paid from this frame to the next, or as the match ended with it.</summary>
    public static readonly StepColumn<float> Reward = new("team/reward");

    readonly StepColumn<float>[] _observations;
    readonly StepColumn<float>[] _actions;
    readonly StepColumn<byte>[] _plays;

    public TeamSpec(IReadOnlyList<TeamRole> roles, int own)
    {
        ArgumentNullException.ThrowIfNull(roles);
        ArgumentOutOfRangeException.ThrowIfNegative(own);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(own, roles.Count);
        Roles = [.. roles];
        Own = own;
        _observations = new StepColumn<float>[roles.Count];
        _actions = new StepColumn<float>[roles.Count];
        _plays = new StepColumn<byte>[roles.Count];
        Frames = new StepSpec();
        Frames.Add(Tick);
        Frames.Add(Next);
        Frames.Add(Over);
        Frames.Add(Reward);
        for (int r = 0; r < roles.Count; r++)
        {
            var role = roles[r];
            int observations = role.Slots * role.Observation.TotalSize, actions = role.Slots * role.Actions.ValueSize;
            _observations[r] = StepColumn<float>.Derived(Named("observation", r), observations, null);
            _actions[r] = StepColumn<float>.Derived(Named("action", r), actions, null);
            _plays[r] = StepColumn<byte>.Derived(Named("plays", r), role.Slots, null);
            Frames.Add(_observations[r], role.Observation, role.Slots);
            Frames.Add(_actions[r], actions);
            Frames.Add(_plays[r], role.Slots);
            Slots += role.Slots;
        }
        Frames.Freeze();
    }

    /// <summary>A behavior whose agents each play for themselves.</summary>
    public static TeamSpec Alone(TeamRole role) => new([role], 0);

    public IReadOnlyList<TeamRole> Roles { get; }
    /// <summary>The index in <see cref="Roles"/> of the behavior the spec was made for.</summary>
    public int Own { get; }
    public TeamRole OwnRole => Roles[Own];
    /// <summary>The slots of every role together.</summary>
    public int Slots { get; }
    public StepSpec Frames { get; }

    /// <summary>[slots, observation size]: each member's latest observation, as the game gave it.</summary>
    public StepColumn<float> Observations(int role) => _observations[role];
    /// <summary>[slots, action values]: each member's latest action, as the game got it.</summary>
    public StepColumn<float> Actions(int role) => _actions[role];
    /// <summary>[slots]: 1 where a member plays.</summary>
    public StepColumn<byte> Plays(int role) => _plays[role];

    static string Named(string column, int role) => column + "_" + role.ToString(CultureInfo.InvariantCulture);
}
