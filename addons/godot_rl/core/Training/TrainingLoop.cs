using System;
using System.Collections.Generic;
using GodotRL.Actions;
using GodotRL.Curriculum;
using GodotRL.Data;
using GodotRL.Diagnostics;
using GodotRL.Keys;
using GodotRL.Seeding;

namespace GodotRL.Training;

/// <summary>
/// Trains or plays a game written in plain C# (an <c>IVectorEnv</c>), without Godot.
/// <para>Steps an <see cref="IVectorEnv"/> with a session (trains) or a decider (plays). After each step the env's game
/// metrics (<see cref="IVectorEnv.TakeMetrics"/>) go to <see cref="TrainingSession.Record"/>, as an agent's
/// <c>RL.record</c> does in a scene. With <c>SessionOptions.Curriculum</c> set, the loop makes an
/// <see cref="EpisodeParams"/> over the driver, hands it to <see cref="IVectorEnv.UseParams"/> before the first reset,
/// and tags each ended episode and each game metric with the draw its env played.
/// One decision batch per tick, row <c>i</c> = env <c>i</c>: <c>Agent</c>, <c>Observation</c>, the previous step's
/// <c>Reward</c> and <c>Outcome</c>, its <c>FinalObservation</c> when it ended, <c>Start</c> (1 on an episode's first
/// decision), <c>Mask</c> (the env's <see cref="IVectorEnv.WriteMasks"/>); the decider writes <c>Action</c> rows in
/// agent units, which go to the env as they are. Allocation-free after the first step.
/// After each step the session polls and updates when its trainer is ready, where its route lets it: a session
/// whose updates run in another process never updates here.</para>
/// </summary>
public sealed class TrainingLoop
{
    readonly IVectorEnv _env;
    readonly TrainingSession? _session;
    readonly IDecider? _decider;
    readonly SeedSequence _seeds;
    readonly ActionLayout _layout;
    readonly DecisionBatch _batch;
    readonly float[] _observations, _finalObservations, _rewards, _actions, _episodeRewards;
    readonly int[] _episodeLengths;
    readonly byte[] _starts;
    readonly StepOutcome[] _outcomes;
    readonly ParamDraw[] _played;
    readonly EnvMetrics _metrics = new();
    EpisodeParams? _params;
    bool _started;
    int _countedEpisodes = int.MaxValue;
    int _ended;
    double _endedRewardSum, _endedLengthSum;

    /// <summary>A loop that trains: the session decides and learns.</summary>
    public TrainingLoop(IVectorEnv env, TrainingSession session)
        : this(env, session ?? throw new ArgumentNullException(nameof(session)), null, session.TrainerContext.Seeds.Spawn("env")) { }

    /// <summary>A loop that only plays: the decider picks the actions.</summary>
    public TrainingLoop(IVectorEnv env, IDecider decider, SeedSequence seeds)
        : this(env, null, decider ?? throw new ArgumentNullException(nameof(decider)), seeds.Spawn("env")) { }

    TrainingLoop(IVectorEnv env, TrainingSession? session, IDecider? decider, SeedSequence envSeeds)
    {
        ArgumentNullException.ThrowIfNull(env);
        _env = env;
        _session = session;
        _decider = decider;
        _seeds = envSeeds;
        _layout = env.Actions.ResolveHeads(HeadCaps.None, new DiagnosticList()).Layout;
        int count = env.Count, observation = env.Observation.TotalSize;
        _batch = new DecisionBatch(DecisionBatch.SpecFor(env.Observation, _layout), count);
        _observations = new float[count * observation];
        _finalObservations = new float[count * observation];
        _rewards = new float[count];
        _actions = new float[count * _layout.ValueSize];
        _episodeRewards = new float[count];
        _episodeLengths = new int[count];
        _starts = new byte[count];
        _outcomes = new StepOutcome[count];
        _played = new ParamDraw[count];
        Array.Fill(_played, ParamDraw.None);
    }

    /// <summary>Steps taken so far, over all the copies of the game.</summary>
    public long Steps { get; private set; }
    /// <summary>The most recent finished episodes.</summary>
    public EpisodeWindow Episodes { get; } = new(100);

    /// <summary>Plays one step in every copy; false once the run has ended.</summary>
    public bool Step()
    {
        if (!_started) Start();
        if (_session is { IsActive: false }) return false;
        var decider = _session?.Trainer ?? _decider!;
        int count = _env.Count;

        FillBatch(count);
        _env.WriteMasks(_layout.MaskSize > 0 ? _batch.Rows.Column(Std.Columns.Mask) : Span<byte>.Empty);
        if (!TryDecide(decider)) return false;
        _batch.Rows.Column(Std.Columns.Action).CopyTo(_actions);
        if (_params is not null)
            for (int i = 0; i < count; i++) _played[i] = _params.Current(i);
        _env.Step(_actions, _observations, _rewards, _outcomes, _finalObservations);
        Steps += count;
        _env.TakeMetrics(_metrics);
        RecordMetrics();

        for (int i = 0; i < count; i++)
        {
            _episodeRewards[i] += _rewards[i];
            _episodeLengths[i]++;
            bool ended = _outcomes[i] != StepOutcome.Continued;
            _starts[i] = ended ? (byte)1 : (byte)0;
            if (!ended) continue;
            var played = _played[i];
            var summary = new EpisodeSummary(i, _episodeRewards[i], _episodeLengths[i], EpisodeResult.None,
                played.Stage, played.Version, ReadOnlyMemory<SourceTotal>.Empty);
            _episodeRewards[i] = 0;
            _episodeLengths[i] = 0;
            EpisodeEnded(_env.Annotate(i, summary));
        }

        if (_session is null) return true;
        _session.Poll();
        _session.UpdateIfReady();
        return _session.IsActive;
    }

    /// <summary>
    /// Trains until the run ends and returns the result. <paramref name="totalSteps"/> null: until a callback ends it.
    /// <para>It replaces <see cref="SessionOptions.TotalSteps"/> of the options you pass. A callback that throws fails the run, and so do steps that cannot be used, such as a mask that allows no choice; a run that cannot start throws.</para>
    /// </summary>
    public static TrainResult Run(IVectorEnv env, ITrainerFactory trainer, long? totalSteps,
        IEnumerable<TrainingCallback>? callbacks = null, SessionOptions? options = null, long seed = 0)
    {
        ArgumentNullException.ThrowIfNull(env);
        ArgumentNullException.ThrowIfNull(trainer);
        var seeds = SeedSequence.Root(seed);
        var list = new CallbackList(ErrorPolicy.Throw);
        foreach (var callback in callbacks ?? []) list.Add(callback);
        var context = new TrainerContext(env.Observation, env.Actions, seeds.Spawn("behavior")) { TotalSteps = totalSteps };
        using var session = new TrainingSession(context, trainer, (options ?? new SessionOptions()) with { TotalSteps = totalSteps }, list);
        if (session.State == SessionState.Failed) throw new InvalidOperationException("The run could not start: " + session.Finished!.Describe());

        var loop = new TrainingLoop(env, session);
        while (loop.Step()) { }

        var finalMetrics = new List<(Metric Metric, float Value)>();
        var frame = session.LastFrame;
        for (int i = 0; i < frame.Count; i++) finalMetrics.Add(frame[i]);
        long steps = session.Trainer!.TotalSteps;
        if (session.Finished!.Status != RunStatus.Failed) session.Policy.Detach();
        return new TrainResult(session.Policy, session.Finished, steps, finalMetrics);
    }

    /// <summary>Plays until <paramref name="episodes"/> episodes ended; returns their mean reward and length.</summary>
    public static EvaluationResult Evaluate(IVectorEnv env, IDecider decider, int episodes, SeedSequence seeds)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(episodes, 1);
        var loop = new TrainingLoop(env, decider, seeds) { _countedEpisodes = episodes };
        while (loop._ended < episodes) loop.Step();
        return new EvaluationResult(episodes, (float)(loop._endedRewardSum / episodes), (float)(loop._endedLengthSum / episodes),
            decider is ITrainer trainer ? trainer.UpdateCount : 0);
    }

    /// <summary>False when the trainer refused the env's steps, which ends the run as failed.</summary>
    bool TryDecide(IDecider decider)
    {
        try
        {
            decider.Decide(_batch);
            return true;
        }
        catch (DiagnosticException problem) when (_session is not null)
        {
            _session.FailOnSteps(problem);
            return false;
        }
    }

    void Start()
    {
        _started = true;
        if (_session is { State: SessionState.Created }) _session.Begin();
        if (_session is { IsActive: false }) return;
        if (_session?.Options.Curriculum is { } driver)
        {
            _params = new EpisodeParams(driver, _env.Count);
            _env.UseParams(_params);
        }
        _env.Reset(_seeds.Seed, _observations);
        Array.Fill(_starts, (byte)1);
    }

    void FillBatch(int count)
    {
        var rows = _batch.Rows;
        rows.Count = count;
        _observations.CopyTo(rows.Column(Std.Columns.Observation));
        _finalObservations.CopyTo(rows.Column(Std.Columns.FinalObservation));
        _rewards.CopyTo(rows.Column(Std.Columns.Reward));
        _outcomes.CopyTo(rows.Column(Std.Columns.Outcome));
        _starts.CopyTo(rows.Column(Std.Columns.Start));
        var agents = rows.Column(Std.Columns.Agent);
        for (int i = 0; i < count; i++) agents[i] = i;
    }

    /// <summary>Tagged with the draw the step played, so a metric of an episode's last step counts for that episode's table.</summary>
    void RecordMetrics()
    {
        for (int i = 0; i < _metrics.Count; i++)
        {
            var (env, metric, value) = _metrics[i];
            _session?.Record(metric, value, _played[env].Version);
        }
        _metrics.Clear();
    }

    void EpisodeEnded(in EpisodeSummary episode)
    {
        Episodes.Add(episode);
        if (_ended < _countedEpisodes)
        {
            _endedRewardSum += episode.Reward;
            _endedLengthSum += episode.Length;
        }
        _ended++;
        _session?.OnEpisodeEnded(episode);
    }
}
