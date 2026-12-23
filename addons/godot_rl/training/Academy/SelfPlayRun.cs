using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.Actions;
using GodotRL.Bridge;
using GodotRL.Diagnostics;
using GodotRL.Distributed;
using GodotRL.Models;
using GodotRL.Seeding;
using GodotRL.SelfPlay;
using GodotRL.Training;

namespace GodotRL.Academy;

/// <summary>
/// Self-play in this process, from the plan of the one module that set it: which sides the scene has, the league where
/// training happens, the caster where the matches are played. Every process plans the same scene, so they agree on the
/// line-ups, which are fixed when training begins. Which side is which is found anew for every match (<see cref="SideFinder"/>),
/// so teams may be made up and players replaced between two matches.
/// </summary>
internal sealed class SelfPlayRun : IDisposable, IMatchListener
{
    public static readonly DiagnosticCode OneSide = new("self_play.one_side", Severity.Error,
        "A behavior plays against itself in an environment that has fewer than two sides that train.",
        "Give the match a second side: two RLTeams, or two agents without a team, under one RLEnvironment. Or list only the behaviors that have opponents under Behaviors of RLSelfPlay.");
    public static readonly DiagnosticCode UnknownSide = new("self_play.unknown_side", Severity.Warning,
        "A match has a side with a combination of behaviors that no side had when training began, so it always plays its newest version, and its matches are not rated.",
        "Put the agents in their teams before training begins: under the RLTeam in the scene, or with add_member() in _ready().");
    public static readonly DiagnosticCode EvaluationIgnored = new("self_play.evaluation_ignored", Severity.Warning,
        "A behavior that plays against itself is not evaluated: its rating already says how strong it is.",
        "Remove the behavior from RLEvaluation, or remove RLEvaluation.");
    public static readonly DiagnosticCode OpponentFitsNobody = new("self_play.opponent_fits_nobody", Severity.Error,
        "A model listed as an opponent cannot play: no behavior in self-play has its name, observations and actions, or no side has all of its behaviors.",
        "Use models trained as the behaviors of this scene, one for each behavior of the side they play.");

    readonly SelfPlayPlan _plan;
    readonly Func<string, bool> _covers;
    readonly bool _coversAll;
    readonly RatingSystem _rating;
    readonly IUpdateRoute _route;
    readonly SeedSequence _seeds;
    readonly DiagnosticList _diagnostics;
    readonly SideFinder _sides;
    /// <summary>Those that play older versions of themselves.</summary>
    readonly HashSet<string> _behaviors = new();
    bool _hasBegun;
    LeagueDriver? _driver;

    SelfPlayRun(ModuleRun run, RatingSystem rating, IUpdateRoute route, SeedSequence seeds, DiagnosticList diagnostics)
    {
        _plan = run.Setup.SelfPlay!;
        _covers = run.Setup.Covers;
        _sides = new SideFinder(_covers);
        _coversAll = run.Setup.Behaviors.Count == 0;
        _rating = rating;
        _route = route;
        _seeds = seeds.Spawn("self_play");
        _diagnostics = diagnostics.Under(run.Module.Name);
        Failed = run.Failed;
    }

    /// <summary>The run cannot play against itself, so none of its behaviors trains: without the others they would learn against nobody.</summary>
    public bool Failed { get; private set; }
    public League League => _plan.League;
    /// <summary>Null where no match is played, or only shown (a learner's preview plays the newest policy on every side).</summary>
    public MatchCaster? Caster { get; private set; }

    public static SelfPlayRun? Of(IReadOnlyList<ModuleRun> modules, IUpdateRoute route, SeedSequence seeds, DiagnosticList diagnostics)
    {
        var run = OnlyOne(modules, module => module.Setup.SelfPlay is not null, "set up self-play", diagnostics);
        if (run is null) return null;
        var rating = OnlyOne(modules, module => module.Setup.Rating is not null, "rate the matches", diagnostics)?.Setup.Rating;
        return new SelfPlayRun(run, rating ?? new EloRating(), route, seeds, diagnostics);
    }

    static ModuleRun? OnlyOne(IReadOnlyList<ModuleRun> modules, Func<ModuleRun, bool> answers, string what, DiagnosticList diagnostics)
    {
        ModuleRun? first = null;
        foreach (var run in modules)
        {
            if (!answers(run)) continue;
            if (first is null) first = run;
            else diagnostics.Error(CallbackList.ExclusiveConflict, run.Module.Name, $"Both {first.Module.Name} and {run.Module.Name} {what}; keep one of them.");
        }
        return first;
    }

    /// <summary>The first plans say which line-ups there are; later ones may bring more sides like them.</summary>
    public void Add(IReadOnlyList<BehaviorPlan> plans)
    {
        if (Failed) return;
        _sides.Know(plans);
        if (_hasBegun) return;
        _hasBegun = true;
        Begin(plans);
    }

    /// <summary>The behavior ended while the scene plays on: its matches are not cast and not rated any more.</summary>
    public void Ended(string behavior) => _sides.Forget(behavior);

    public void MatchBegins(in MatchStart match, DecisionRequests requests)
    {
        if (Caster is null) return;
        Caster.NextMatch(match.Environment, requests.PlacesOf(match), match.Decided, _sides.Of(requests.MembersOf(match)));
    }

    /// <summary>The training agents of every environment. An agent without one is alone.</summary>
    static IEnumerable<List<SideMember>> Environments(IReadOnlyList<BehaviorPlan> plans)
    {
        var environments = new Dictionary<ulong, List<SideMember>>();
        foreach (var plan in plans)
        foreach (var agent in plan.Agents)
        {
            ulong environment = RL.EnvironmentOf(agent.Body)?.GetInstanceId() ?? agent.Body.GetInstanceId();
            if (!environments.TryGetValue(environment, out var members)) environments[environment] = members = new List<SideMember>();
            ulong side = SceneTeam.Of(agent.Body)?.Id ?? agent.Body.GetInstanceId();
            members.Add(new SideMember(unchecked((long)side), unchecked((long)plan.Behavior.Resource.GetInstanceId()), Starts: true));
        }
        return environments.Values;
    }

    bool Begin(IReadOnlyList<BehaviorPlan> plans)
    {
        var covered = plans.Where(plan => _covers(plan.Name)).ToDictionary(plan => unchecked((long)plan.Behavior.Resource.GetInstanceId()), plan => plan.Name);
        var playable = new List<List<SideMember>>();
        foreach (var members in Environments(plans))
        {
            var inSelfPlay = members.Where(member => covered.ContainsKey(member.Behavior)).Select(member => covered[member.Behavior]).Distinct().ToArray();
            if (inSelfPlay.Length == 0) continue;
            if (members.Select(member => member.Side).Distinct().Count() >= 2) playable.Add(members);
            else if (!_coversAll) return Fail(OneSide, $"{string.Join(", ", inSelfPlay)} has no opponent in its environment.");
        }
        if (playable.Count == 0) return Fail(OneSide, "No environment of this scene has two sides that train.");
        _sides.Fix(playable);
        var withVersions = _sides.LineUps.Where(_sides.KeepsVersions).ToArray();
        _behaviors.UnionWith(withVersions.SelectMany(lineUp => lineUp.Behaviors));
        var opponents = _plan.Opponents.Select(opponent => new OpponentModels(opponent, plans, _behaviors)).ToArray();
        foreach (var opponent in opponents)
        {
            if (opponent.Unusable is { } model) return Fail(OpponentFitsNobody, $"{opponent.Name}: its model {model} fits none of {string.Join(", ", _behaviors)}.");
            if (!withVersions.Any(opponent.CanPlay))
                return Fail(OpponentFitsNobody, $"{opponent.Name} can play none of the sides {string.Join(", ", withVersions.Select(l => l.ToString()))}.");
        }
        var rules = _plan.Rules with
        {
            Rating = _rating,
            KeepsVersions = _sides.KeepsVersions,
            Opponents = [.. opponents.Select(o => new FixedOpponent(o.Name, o.Weight, o.Rating, o.CanPlay))],
        };
        if (_route.Role.Trains() && !Open(_sides.LineUps, rules)) return false;
        if (_route.Scene == SceneDrive.Collect)
        {
            Caster = new MatchCaster(_sides.LineUps.Count, rules.PoolSize, [.. opponents.Select((o, i) => o.Players(_seeds.Spawn("opponent").Spawn(i)))], _route.Synced, _seeds);
            _route.Messages.RoundEnding += SendResults;
        }
        return true;
    }

    bool Open(IReadOnlyList<LineUp> lineUps, SelfPlayRules rules)
    {
        try
        {
            _plan.League.Open(lineUps, rules);
        }
        catch (DiagnosticException e)
        {
            _diagnostics.AddRange(e.Diagnostics);
            Failed = true;
            return false;
        }
        _driver = new LeagueDriver(_plan.League, rules, _route.Messages, _route.Synced);
        _route.Synced.ApplyPending(); // The first match is cast in this tick, before the first boundary.
        return true;
    }

    bool Fail(DiagnosticCode code, string text)
    {
        _diagnostics.Error(code, "", text);
        Failed = true;
        return false;
    }

    void SendResults() => Caster?.SendResults(_route.Messages);

    public SinkCasting? CastingFor(string behavior) => Caster is not null && _behaviors.Contains(behavior) ? new SinkCasting(Caster, behavior) : null;
    public IRatingSource? RatingOf(string behavior) => _driver is not null && _behaviors.Contains(behavior) ? new LiveRating(_driver, behavior) : null;
    public TrainingCallback? CallbackFor(string behavior) => _driver is not null && _behaviors.Contains(behavior) ? new LeagueCallback(_driver, behavior) : null;

    /// <summary>A rated behavior is not evaluated too: it says so once, where training happens.</summary>
    public EvaluationPlan? EvaluationOf(string behavior, EvaluationPlan? evaluation, DiagnosticList diagnostics)
    {
        if (evaluation is null || !_behaviors.Contains(behavior)) return evaluation;
        if (_route.Role.Trains()) diagnostics.Warn(EvaluationIgnored, behavior, $"Behavior '{behavior}' plays against itself, so RLEvaluation does nothing for it.");
        return null;
    }

    public void Dispose()
    {
        _route.Messages.RoundEnding -= SendResults;
        _driver?.Dispose();
    }

    sealed class LiveRating(LeagueDriver driver, string behavior) : IRatingSource
    {
        public float Rating => driver.RatingOf(behavior)!.Value;
    }

    /// <summary>Gives the league a behavior's newest model when one is due, and charts its rating.</summary>
    sealed class LeagueCallback(LeagueDriver driver, string behavior) : TrainingCallback
    {
        public override void BeforeUpdate(TrainingContext ctx) => ctx.Record(SelfPlayMetrics.Rating, driver.RatingOf(behavior)!.Value);

        public override void AfterUpdate(in UpdateInfo update, TrainingContext ctx)
        {
            if (!ctx.IsPreflight) driver.Updated(behavior, ctx.Clock.Steps, () => ctx.Policy.Export(ModelLevel.Intermediate));
        }
    }

    /// <summary>A listed opponent's models by the behavior each plays: the one it was trained as, or the only one there is.</summary>
    sealed class OpponentModels
    {
        readonly ListedOpponent _opponent;
        readonly Dictionary<string, ModelFile>? _models;

        public OpponentModels(ListedOpponent opponent, IReadOnlyList<BehaviorPlan> plans, IReadOnlySet<string> behaviors)
        {
            _opponent = opponent;
            if (opponent.Models is not { } models) return;
            _models = new Dictionary<string, ModelFile>();
            foreach (var (trainedAs, model) in models)
            {
                string behavior = behaviors.Count == 1 ? behaviors.First() : trainedAs;
                if (behaviors.Contains(behavior) && Fits(model, plans.First(plan => plan.Name == behavior).Agents[0])) _models[behavior] = model;
                else Unusable ??= trainedAs.Length > 0 ? $"of '{trainedAs}'" : "without a behavior name";
            }
        }

        /// <summary>A model that fits no behavior in self-play; null when all do.</summary>
        public string? Unusable { get; }
        public string Name => _opponent.Name;
        public float Weight => _opponent.Weight;
        public float Rating => _opponent.Rating;
        public bool CanPlay(LineUp lineUp) => _models is null || lineUp.Behaviors.All(_models.ContainsKey);
        public SidePlayers? Players(SeedSequence seeds) => _models is null ? null : new SidePlayers(_models, seeds);

        static bool Fits(ModelFile model, IAgent agent) =>
            model.Header.Observations.Equals(agent.Observation) && Shapes(model.Header.Actions).SequenceEqual(Shapes(agent.Actions));

        /// <summary>Without the heads: another algorithm may have trained the model.</summary>
        static IEnumerable<(string?, ActionBranchKind, int, ContinuousRange)> Shapes(ActionSpec actions) =>
            actions.Branches.Select(branch => (branch.Name, branch.Kind, branch.Size, branch.Range));
    }
}
