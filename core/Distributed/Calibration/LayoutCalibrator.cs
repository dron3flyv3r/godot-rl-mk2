using System;
using GodotRL.Distributed.Launch;
using GodotRL.Distributed.Layout;
using GodotRL.Distributed.Status;

namespace GodotRL.Distributed.Calibration;

/// <summary>
/// Runs a calibration: asks the <see cref="LayoutSearch"/> for a layout, measures it with a <see cref="TrialHost"/> (whose
/// workers run the isolation probe only when the <see cref="IsolationJudge"/> <see cref="IsolationJudge.Probes"/> it), has
/// the judge give it its isolation verdict, gives the search the measurement, and repeats until it is done. While it runs
/// it keeps <see cref="LearnerStatus.Calibration"/> current (trial, trials at most, elapsed, results, the layout being
/// measured), so the Workers tab shows it. Never blocks: <see cref="Poll"/> once per tick. Usable without a scene (over a
/// <c>LoopbackTransport</c> with a launcher that starts <see cref="TrialWorker"/>s in the same process).
/// </summary>
public sealed class LayoutCalibrator : IDisposable
{
    readonly ITransport _transport;
    readonly IWorkerLauncher _launcher;
    readonly CalibrationSettings _settings;
    readonly LearnerStatus _status;
    readonly string _buildId;
    readonly Func<string> _newToken;
    readonly TimeProvider _clock;
    readonly Action<int, string>? _output;
    CalibrationSettings _running;
    LayoutSearch? _search;
    IsolationJudge? _judge;
    TrialHost? _trial;
    CalibrationStatus? _progress;
    long _startedAt;
    int _runs;

    public LayoutCalibrator(ITransport transport, IWorkerLauncher launcher, CalibrationSettings settings, LearnerStatus status,
        string buildId, Func<string>? newToken = null, TimeProvider? clock = null, Action<int, string>? output = null)
    {
        ArgumentNullException.ThrowIfNull(transport);
        ArgumentNullException.ThrowIfNull(launcher);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(status);
        _transport = transport;
        _launcher = launcher;
        _settings = _running = settings;
        _status = status;
        _buildId = buildId;
        _newToken = newToken ?? (() => Guid.NewGuid().ToString("N"));
        _clock = clock ?? TimeProvider.System;
        _output = output;
    }

    public CalibrationSettings Settings => _settings;
    public LearnerStatus Status => _status;
    public bool IsRunning => _search is { IsDone: false };
    /// <summary>The decision, once a started calibration is done; null before and while it runs.</summary>
    public CalibrationOutcome? Outcome { get; private set; }

    /// <summary>
    /// Starts a calibration under <paramref name="budget"/> (the run's behaviors' update sizes; null: the settings' own). A
    /// running one is not restarted. Clears the last <see cref="Outcome"/>.
    /// </summary>
    public void Start(CalibrationBudget? budget = null)
    {
        if (IsRunning) return;
        Outcome = null;
        _running = budget is { } bound ? _settings with { Budget = bound } : _settings;
        _search = new LayoutSearch(_running);
        _judge = new IsolationJudge(_running);
        _startedAt = _clock.GetTimestamp();
        _progress = _status.Calibration = new CalibrationStatus();
        BeginNextTrial();
    }

    public void Poll()
    {
        if (_search is not { IsDone: false } search || _progress is not { } progress) return;
        progress.ElapsedSeconds = _clock.GetElapsedTime(_startedAt).TotalSeconds;
        if (_trial is null) return;
        _trial.Poll();
        if (!_trial.IsDone) return;
        var result = _trial.Result;
        _trial.Dispose();
        _trial = null;
        search.Report(_judge!.Judge(result));
        ShowResults(search, progress);
        BeginNextTrial();
    }

    /// <summary>Starts the next trial; a trial that cannot even start (the launcher threw) counts as a failed one.</summary>
    void BeginNextTrial()
    {
        var search = _search!;
        var progress = _progress!;
        while (search.Next is { } layout)
        {
            progress.Trial = search.Trials.Count + 1;
            progress.Trials = search.TrialsAtMost;
            progress.Measuring = layout;
            var trial = _judge!.Probes(layout) ? _running : _running with { IsolationTicks = 0 };
            try
            {
                _trial = new TrialHost(layout, _transport, _launcher, trial, _buildId, _newToken(), $"calibration-{++_runs}", _clock, _output);
                return;
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                search.Report(TrialResult.Failing(layout, $"the trial could not start: {e.Message}"));
                ShowResults(search, progress);
            }
        }
        Finish(search);
    }

    static void ShowResults(LayoutSearch search, CalibrationStatus progress)
    {
        progress.Results.Clear();
        progress.Results.AddRange(search.Trials);
        progress.Measuring = search.Next;
        progress.Trials = search.TrialsAtMost;
    }

    void Finish(LayoutSearch search)
    {
        Outcome = search.Outcome(_clock.GetUtcNow());
        Outcome.ApplyTo(_status);
        _progress = null;
    }

    /// <summary>Ends a running calibration without an outcome (its trial workers are stopped); a later <see cref="Start"/> begins anew.</summary>
    public void Cancel()
    {
        _trial?.Dispose();
        _trial = null;
        _search = null;
        _judge = null;
        if (_progress is null) return;
        _progress = null;
        _status.Calibration = null;
    }

    public void Dispose() => Cancel();
}
