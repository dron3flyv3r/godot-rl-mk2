using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using GodotRL.Models.Renaming;
using GodotRL.Policies;
using GodotRL.State;
using GodotRL.Training.Session;

namespace GodotRL.Training;

/// <summary>
/// Everything one run of a <see cref="TrainingSession"/> creates: trainer, windows, clocks, components, state tree.
/// Leaving preflight replaces the whole object, so nothing is reset field by field.
/// </summary>
internal sealed class SessionRun : IStateful, IDisposable
{
    public const int RecentEpisodes = 100;

    readonly Stopwatch _wall = new();
    TimeSpan _wallBefore;

    public SessionRun(ITrainer trainer, SessionOptions options, CallbackList callbacks, IProgressRanking ranking, bool preflight)
    {
        Trainer = trainer;
        IsPreflight = preflight;
        Policy = new TrainedPolicy(trainer);
        Progress = new EpisodeWindow(Math.Max(1, options.ProgressEpisodes));
        var folder = preflight ? null : options.Folder;
        Best = new BestModelKeeper(folder, ranking);
        Metrics = folder is null ? null : new MetricsWriter(folder);

        State.Add("trainer", trainer.State);
        State.Add("session", this);
        if (trainer.Get<GraphPolicy>() is { } policy) State.Add(StoredNetwork.StateName, new StoredNetwork(policy.Network.Graph), optional: true);
        if (options.Curriculum is { } curriculum && options.SaveCurriculum) State.Add("curriculum", curriculum);
        AddStatefulCallbacks(callbacks);
        Checkpoints = folder is null ? null : new CheckpointWriter(folder, State, options.KeepCheckpoints);
    }

    public ITrainer Trainer { get; }
    public TrainedPolicy Policy { get; }
    public bool IsPreflight { get; }
    /// <summary>Current-stage episodes the progress reading is the mean of.</summary>
    public EpisodeWindow Progress { get; }
    /// <summary>Every recent episode, for the success and failure rates.</summary>
    public EpisodeWindow Recent { get; } = new(RecentEpisodes);
    public SpeedMeter Speed { get; } = new();
    public MetricFrame Frame { get; } = new();
    public GameMetrics Game { get; } = new();
    public BestModelKeeper Best { get; }
    public MetricsWriter? Metrics { get; }
    public StateTree State { get; } = new();
    public CheckpointWriter? Checkpoints { get; }
    public ProgressReading? LastProgress { get; set; }
    public bool CheckpointRequested { get; set; }
    /// <summary>A checkpoint could not be written, and the run has said so.</summary>
    public bool ReportedLostCheckpoint { get; set; }
    /// <summary>When <c>OnPoll</c> last ran; null before the first poll.</summary>
    public TimeSpan? LastPoll { get; set; }
    /// <summary>Goals already noted under <see cref="SessionOptions.KeepTrainingAfterGoal"/>, by kind and callback.</summary>
    public HashSet<(FinishKind Kind, string? By)> NotedGoals { get; } = new();

    public double EpisodeRewardSum { get; set; }
    public long EpisodeLengthSum { get; set; }
    public int EpisodesSinceUpdate { get; set; }
    public RewardTotals Rewards { get; } = new();

    /// <summary>Wall time of the run, including the time before a resume.</summary>
    public TimeSpan Elapsed => _wallBefore + _wall.Elapsed;

    public void StartClocks()
    {
        _wall.Start();
        Speed.Sample(Trainer.TotalSteps);
        Speed.Resume();
    }

    /// <summary>The run's wall time and speed window count from now; the time before a resume stays.</summary>
    public void RestartClocks()
    {
        _wall.Restart();
        LastPoll = null;
        Speed.Sample(Trainer.TotalSteps);
    }

    public void AddEpisode(in EpisodeSummary episode, bool countsForProgress)
    {
        Recent.Add(episode);
        if (countsForProgress) Progress.Add(episode);
        EpisodeRewardSum += episode.Reward;
        EpisodeLengthSum += episode.Length;
        EpisodesSinceUpdate++;
        Rewards.Add(episode);
    }

    public void ClearEpisodesSinceUpdate()
    {
        EpisodeRewardSum = 0;
        EpisodeLengthSum = 0;
        EpisodesSinceUpdate = 0;
        Rewards.ClearSums();
    }

    public void Save(StateWriter w)
    {
        w.Double("elapsed_seconds", Elapsed.TotalSeconds);
        Progress.Save(w.Child("progress"));
        Recent.Save(w.Child("recent"));
        Best.Save(w.Child("best"));
        if (LastProgress is { } last)
        {
            last.Save(w.Child("last_progress"));
        }
    }

    public void Load(StateReader r)
    {
        _wallBefore = TimeSpan.FromSeconds(r.Double("elapsed_seconds"));
        _wall.Reset();
        Progress.Load(r.Child("progress"));
        Recent.Load(r.Child("recent"));
        Best.Load(r.Child("best"));
        LastProgress = null;
        if (r.HasChild("last_progress")) LastProgress = ProgressReading.Load(r.Child("last_progress"));
    }

    public void Dispose()
    {
        Metrics?.Dispose();
        Trainer.Dispose();
    }

    /// <summary>Stateful callbacks under <c>callbacks/&lt;type name in snake_case&gt;</c> (a second of a type gets <c>_2</c>).</summary>
    void AddStatefulCallbacks(CallbackList callbacks)
    {
        StateTree? tree = null;
        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (callback, _) in callbacks.Items)
        {
            if (callback is not IStateful stateful) continue;
            tree ??= State.Child("callbacks");
            string name = SnakeCase(callback.GetType().Name);
            string unique = name;
            for (int n = 2; !used.Add(unique); n++) unique = name + "_" + n;
            tree.Add(unique, stateful);
        }
    }

    static string SnakeCase(string typeName)
    {
        var name = new StringBuilder(typeName.Length + 4);
        foreach (char c in typeName)
        {
            if (!char.IsLetterOrDigit(c)) continue;
            if (char.IsUpper(c) && name.Length > 0) name.Append('_');
            name.Append(char.ToLowerInvariant(c));
        }
        return name.Length > 0 ? name.ToString() : "callback";
    }
}
