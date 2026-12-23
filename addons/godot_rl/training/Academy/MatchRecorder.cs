using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Godot;
using GodotRL.Bridge;
using GodotRL.Distributed;
using GodotRL.Distributed.Evaluation;
using GodotRL.Matches;
using GodotRL.SelfPlay;
using GodotRL.Training;

namespace GodotRL.Academy;

/// <summary>
/// Notes how every match ends where it is played, and counts it where training happens, with or without self-play. It hears of a
/// match before self-play does, so it still knows who played the one that ended. A match nobody trains in, or that an evaluation
/// played a part of, is not counted.
/// </summary>
internal sealed class MatchRecorder : IMatchListener, IDisposable
{
    readonly AgentStepper _stepper;
    readonly IUpdateRoute _route;
    readonly SelfPlayRun? _selfPlay;
    readonly Func<EvaluationRequests?> _evaluations;
    readonly Dictionary<long, string> _trained = new();
    readonly Dictionary<long, Match> _matches = new();
    readonly List<FinishedSide> _finished = new();
    readonly MatchLog _log = new();
    readonly IDisposable? _subscription;
    double _seconds;

    public MatchRecorder(AgentStepper stepper, IUpdateRoute route, MatchTally tally, SelfPlayRun? selfPlay, Func<EvaluationRequests?> evaluations)
    {
        (_stepper, _route, _selfPlay, _evaluations) = (stepper, route, selfPlay, evaluations);
        _stepper.Ticked += Advance;
        _route.Messages.RoundEnding += Send;
        if (route.Role.Trains()) _subscription = route.Messages.On(MatchLog.Channel, message => MatchLog.Read(message.Payload, tally.Add));
    }

    public bool ChangesPlayers => _selfPlay is { ChangesPlayers: true };

    /// <summary>The behaviors that train; a side without one is an opponent from outside the run.</summary>
    public void Know(IReadOnlyList<BehaviorPlan> plans)
    {
        foreach (var plan in plans) _trained[unchecked((long)plan.Behavior.Resource.GetInstanceId())] = plan.Name;
    }

    /// <summary>The behavior no longer trains: its finished model plays on.</summary>
    public void Ended(string behavior)
    {
        foreach (var (id, name) in _trained)
            if (name == behavior) _trained.Remove(id);
    }

    public void MatchBegins(in MatchStart match, DecisionRequests requests)
    {
        if (_matches.Remove(match.Environment, out var ended) && !IsEvaluated(ended)) Note(ended, requests.PlacesOf(match));
        if (Counts(requests.MembersOf(match))) _matches[match.Environment] = new Match(_seconds, _evaluations()?.IsPlaying == true, EvaluationsBegun, SidesOf(requests.MembersOf(match)));
        if (ChangesPlayers) _selfPlay!.MatchBegins(match, requests);
    }

    long EvaluationsBegun => _evaluations()?.Begun ?? 0;

    bool IsEvaluated(Match match) => _evaluations() is { } evaluations && (match.BeganEvaluated || evaluations.IsPlaying || evaluations.Begun != match.EvaluationsBegun);

    /// <summary>Whether it has two sides and one of them trains here.</summary>
    bool Counts(ReadOnlySpan<SideMember> members)
    {
        if (_route.Scene != SceneDrive.Collect) return false;
        bool trains = false, hasOpponent = false;
        foreach (var member in members)
        {
            trains |= _trained.ContainsKey(member.Behavior);
            hasOpponent |= member.Side != members[0].Side;
        }
        return trains && hasOpponent;
    }

    void Note(Match match, ReadOnlySpan<SidePlace> places)
    {
        _finished.Clear();
        foreach (var (id, rank) in places)
            _finished.Add(!match.Sides.TryGetValue(id, out var side) ? new FinishedSide(FinishedSide.Latecomer, Cast.Live, rank)
                : new FinishedSide(side.Name, side.Trains ? _selfPlay?.CastOf(id) ?? Cast.Live : Cast.Fixed(Cast.Unlisted), rank));
        if (_finished.Count >= 2) _log.Add((float)(_seconds - match.Began), CollectionsMarshal.AsSpan(_finished));
    }

    Dictionary<long, Side> SidesOf(ReadOnlySpan<SideMember> members)
    {
        var behaviors = new Dictionary<long, List<long>>();
        foreach (var member in members)
        {
            if (!behaviors.TryGetValue(member.Side, out var known)) behaviors[member.Side] = known = new List<long>();
            known.Add(member.Behavior);
        }
        return behaviors.ToDictionary(side => side.Key, side => new Side(LineUpOf(side.Value).ToString(), side.Value.Any(_trained.ContainsKey)));
    }

    /// <summary>What self-play calls the side (<see cref="SideFinder"/>): by its behaviors that play older versions, else by those that train, else by all.</summary>
    LineUp LineUpOf(List<long> behaviors)
    {
        var trained = behaviors.Where(_trained.ContainsKey).Select(id => _trained[id]).ToArray();
        var older = trained.Where(name => _selfPlay?.PlaysOlderVersions(name) == true).ToArray();
        return new LineUp(older.Length > 0 ? older : trained.Length > 0 ? trained : behaviors.Select(NameOf));
    }

    static string NameOf(long behavior) =>
        GodotObject.InstanceFromId(unchecked((ulong)behavior)) is Resource resource ? resource.Call(RLContract.Behavior.DisplayName).AsString() : "";

    void Advance() => _seconds += _stepper.GetPhysicsProcessDeltaTime();

    void Send()
    {
        if (_log.IsEmpty) return;
        _route.Messages.Send(MatchLog.Channel, _log.Written);
        _log.Clear();
    }

    public void Dispose()
    {
        if (GodotObject.IsInstanceValid(_stepper)) _stepper.Ticked -= Advance;
        _route.Messages.RoundEnding -= Send;
        _subscription?.Dispose();
    }

    /// <summary>The match an environment plays now, by the instance ids of its sides.</summary>
    sealed record Match(double Began, bool BeganEvaluated, long EvaluationsBegun, Dictionary<long, Side> Sides);

    readonly record struct Side(string Name, bool Trains);
}
