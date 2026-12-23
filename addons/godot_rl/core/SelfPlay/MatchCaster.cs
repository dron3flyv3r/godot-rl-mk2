using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using GodotRL.Diagnostics;
using GodotRL.Distributed;
using GodotRL.Distributed.Sync;
using GodotRL.Seeding;

namespace GodotRL.SelfPlay;

/// <summary>
/// A side of an environment: the id its agents' rows carry, its line-up (an index into the run's; <see cref="NotInSelfPlay"/> for none),
/// and whether one of its agents plays from the start of the match.
/// </summary>
public readonly record struct MatchSide(long Id, int LineUp, bool Starts = true)
{
    public const int NotInSelfPlay = -1;
    public bool IsInSelfPlay => LineUp != NotInSelfPlay;
}

/// <summary>A side's place in the match that just ended; equal places are a draw.</summary>
public readonly record struct SidePlace(long Side, int Rank);

/// <summary>
/// Decides, where the matches are played, who plays each side of the next match. In every environment one side is the
/// learning side and plays the newest policy; the sides take turns at it. The others are drawn from the odds of their line-up.
/// It also collects how the matches ended (<see cref="SendResults"/>).
/// </summary>
public sealed class MatchCaster
{
    public static readonly DiagnosticCode NoResult = new("match.no_result", Severity.Warning,
        "The matches of a self-play run keep ending without a result, so each counts as a draw and the rating says nothing.",
        "Call end_match() with the winner, end_match_ranked() or end_match_draw() when a match is over.");
    const int MatchesWithoutResult = 20;

    readonly Dictionary<long, Arena> _arenas = new();
    readonly Dictionary<long, SideCast> _casts = new();
    readonly SidePlayers?[] _fixed;
    readonly OpponentOdds[] _odds;
    readonly Dictionary<Cast, SidePlayers>[] _saved;
    readonly SeedSequence _seeds;
    readonly Rng _rng;
    readonly MatchReport _report = new();
    readonly List<PlayedSide> _played = new();
    int _undecided;

    /// <param name="fixedPlayers">The players of each listed opponent, in the order of <see cref="SelfPlayRules.Opponents"/>; null for the game's heuristic.</param>
    public MatchCaster(int lineUps, int poolSize, IReadOnlyList<SidePlayers?> fixedPlayers, SyncedValues synced, SeedSequence seeds)
    {
        ArgumentNullException.ThrowIfNull(fixedPlayers);
        ArgumentNullException.ThrowIfNull(synced);
        _fixed = [.. fixedPlayers];
        _seeds = seeds;
        _rng = seeds.Spawn("cast").Rng();
        _odds = new OpponentOdds[lineUps];
        _saved = new Dictionary<Cast, SidePlayers>[lineUps];
        for (int i = 0; i < lineUps; i++)
        {
            int lineUp = i;
            _odds[i] = OpponentOdds.LatestOnly;
            _saved[i] = new Dictionary<Cast, SidePlayers>();
            for (int slot = 0; slot < poolSize; slot++) WatchSlot(synced, lineUp, slot);
            synced.Watch(SelfPlayKeys.Odds(lineUp), odds => _odds[lineUp] = odds);
        }
    }

    void WatchSlot(SyncedValues synced, int lineUp, int slot)
    {
        var held = Cast.Live;
        synced.Watch(SelfPlayKeys.Slot(lineUp, slot), saved =>
        {
            _saved[lineUp].Remove(held);
            held = Cast.Saved(saved.Id);
            _saved[lineUp][held] = SidePlayers.Of(saved, _seeds.Spawn("line_up").Spawn(lineUp).Spawn(saved.Id));
        });
    }

    /// <summary>Who plays <paramref name="side"/> now; the newest policy for a side that was not there when the match began.</summary>
    public SideCast CastOf(long side) => _casts.GetValueOrDefault(side);

    /// <summary>The line-up of <paramref name="side"/>; <see cref="MatchSide.NotInSelfPlay"/> for one that is in no match.</summary>
    public int LineUpOf(long side)
    {
        foreach (var arena in _arenas.Values)
            if (arena.LineUpOf(side) is var lineUp and not MatchSide.NotInSelfPlay) return lineUp;
        return MatchSide.NotInSelfPlay;
    }

    /// <summary>
    /// A match ended and the next begins: the result is noted and every side is cast anew.
    /// </summary>
    /// <param name="places">The sides that played; empty before the first match.</param>
    /// <param name="decided">Whether the game said how the match ended.</param>
    /// <param name="sides">The sides of the match that begins.</param>
    public void NextMatch(long environment, ReadOnlySpan<SidePlace> places, bool decided, ReadOnlySpan<MatchSide> sides)
    {
        if (!_arenas.TryGetValue(environment, out var arena)) _arenas[environment] = arena = new Arena(_arenas.Count);
        Note(arena, places, decided);
        arena.Ended(places);
        foreach (var side in arena.Sides) _casts.Remove(side.Id);
        int learning = arena.Begin(sides);
        for (int i = 0; i < sides.Length; i++)
            _casts[sides[i].Id] = i == learning || !sides[i].IsInSelfPlay ? SideCast.Live : Draw(sides[i].LineUp);
    }

    SideCast Draw(int lineUp)
    {
        var cast = _odds[lineUp].Draw(_rng);
        return cast.Kind switch
        {
            CastKind.Saved => _saved[lineUp].TryGetValue(cast, out var players) ? new SideCast(cast, players) : SideCast.Live,
            CastKind.Fixed => new SideCast(cast, _fixed[cast.Id]),
            _ => SideCast.Live,
        };
    }

    void Note(Arena arena, ReadOnlySpan<SidePlace> places, bool decided)
    {
        _played.Clear();
        foreach (var (id, rank) in places)
            if (arena.LineUpOf(id) is var lineUp and not MatchSide.NotInSelfPlay) _played.Add(new PlayedSide(lineUp, CastOf(id).Cast, rank));
        if (_played.Count < 2) return;
        _report.Add(CollectionsMarshal.AsSpan(_played));
        _undecided = decided ? 0 : _undecided + 1;
        if (_undecided == MatchesWithoutResult)
            RLLog.WarnOnce(NoResult, $"{MatchesWithoutResult} matches in a row ended without a result.", nameof(MatchCaster));
    }

    /// <summary>The matches since the last call, on their way to the league. Once per round, also when there were none: the league takes one report of each worker per round.</summary>
    public void SendResults(ModuleRouter messages)
    {
        ArgumentNullException.ThrowIfNull(messages);
        if (_report.IsEmpty && messages.Role == ProcessRole.Local) return;
        messages.Send(SelfPlayKeys.Results, _report.Written);
        _report.Clear();
    }

    /// <summary>One environment's sides and whose turn it is to learn. Environments start at different sides, so all of them learn from the start.</summary>
    sealed class Arena(int turn)
    {
        readonly List<long> _cameLate = new();
        int _turn = turn;

        public List<MatchSide> Sides { get; } = new();

        public int LineUpOf(long id)
        {
            foreach (var side in Sides)
                if (side.Id == id) return side.LineUp;
            return MatchSide.NotInSelfPlay;
        }

        /// <summary>Which sides of the match that ended came in after its start: they are expected to do so again.</summary>
        public void Ended(ReadOnlySpan<SidePlace> places)
        {
            _cameLate.Clear();
            foreach (var place in places)
            foreach (var side in Sides)
                if (side.Id == place.Side && !side.Starts) _cameLate.Add(side.Id);
        }

        /// <summary>
        /// The learning side of the match that begins; -1 for none. Sides take turns, also one without older versions, so its opponent
        /// gets to play one. One that sits out is passed over, as long as two others are expected to play.
        /// </summary>
        public int Begin(ReadOnlySpan<MatchSide> sides)
        {
            Sides.Clear();
            Sides.AddRange(sides);
            int expected = 0;
            foreach (var side in Sides) expected += IsExpected(side) ? 1 : 0;
            if (expected >= 2) return ExpectedAt(_turn++ % expected);
            return Sides.Count == 0 ? -1 : _turn++ % Sides.Count;
        }

        bool IsExpected(MatchSide side) => side.Starts || _cameLate.Contains(side.Id);

        int ExpectedAt(int place)
        {
            for (int i = 0; i < Sides.Count; i++)
                if (IsExpected(Sides[i]) && place-- == 0) return i;
            return -1;
        }
    }
}
