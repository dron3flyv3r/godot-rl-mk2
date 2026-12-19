using System;
using GodotRL.Diagnostics;
using GodotRL.Distributed.Layout;

namespace GodotRL.Distributed.Calibration;

/// <summary>
/// The Auto layout: the cached one when it is valid for the request (and was measured holding the same
/// <see cref="FixedNumbers"/>), else a calibration (the first Auto run, a stale cache,
/// or a <see cref="Recalibrate"/> request). <see cref="Layout"/> returns null while it measures and drives it, so a host
/// that asks once per tick until it gets a layout (the learner's route) needs nothing else. A request that changes while
/// it measures (a behavior that arrived late) starts the calibration again for the new one. A successful calibration is
/// cached; a failed one gives one process (<c>1 × 1</c>), is not cached and says why in <see cref="Failure"/>. The outcome
/// in use, measured or cached, is reported once under <paramref name="where"/> (the <c>RLMultiProcess</c> node's
/// diagnostics path; <see cref="CalibrationOutcome.Report"/>: <see cref="CalibrationFailed"/>, <see cref="TrialFailed"/>,
/// or what the copy-isolation check found). <paramref name="allowLargerUpdates"/>
/// (<c>RLMultiProcess.allow_larger_updates</c>) lets it pick a layout that raises an update past its behaviors' Steps per
/// update. Disposing it ends a calibration that still runs (its trial workers are stopped).
/// </summary>
public sealed class CalibratingLayoutSource(LayoutCache cache, LayoutCalibrator calibrator, bool allowLargerUpdates = false, string where = "")
    : ILayoutSource, IDisposable
{
    public static readonly DiagnosticCode CalibrationFailed = new("multiprocess.calibration_failed", Severity.Warning,
        "Calibration could not measure the machine, so Auto uses one worker with one copy.",
        "Read the reason in the message (a trial worker did not start or exited); fix it and recalibrate from the Train menu, or set the layout by hand on the RLMultiProcess node.");

    public static readonly DiagnosticCode TrialFailed = new("multiprocess.trial_failed", Severity.Info,
        "A calibration trial could not be measured, so calibration skipped its layout and chose among the others.",
        "Read the reason in the message (a trial worker did not start, exited or went quiet); if it keeps happening, fix it and recalibrate from the Train menu, or set the layout by hand on the RLMultiProcess node.");

    bool _recalibrate;
    LayoutRequest? _calibrating;

    public LayoutCache Cache => cache;
    FixedNumbers Fixed => calibrator.Settings.Fixed;
    /// <summary>The layout in use and where it came from, once <see cref="Layout"/> returned one.</summary>
    public CalibrationOutcome? Outcome { get; private set; }
    public bool IsCalibrating => calibrator.IsRunning;
    public string? Failure => Outcome?.Failure;

    /// <summary>The next <see cref="Layout"/> call measures again, whatever the cache holds.</summary>
    public void Recalibrate()
    {
        _recalibrate = true;
        Outcome = null;
    }

    public void Dispose() => calibrator.Dispose();

    public WorkerLayout? Layout(LayoutRequest request)
    {
        if (Outcome is not null) return Outcome.Layout;
        var asked = request with { Budget = request.Budget with { AllowLargerUpdates = request.Budget.AllowLargerUpdates || allowLargerUpdates } };
        if (_calibrating is { } running && running != asked)
        {
            calibrator.Cancel();
            _calibrating = null;
        }
        if (_calibrating is null)
        {
            if (!_recalibrate && cache.Find(asked.Key, asked.Budget, Fixed) is { } cached)
            {
                cached.ApplyTo(calibrator.Status);
                return Use(cached);
            }
            _recalibrate = false;
            cache.Forget(asked.Key.Scene, Fixed);
            _calibrating = asked;
            calibrator.Start(asked.Budget);
        }
        calibrator.Poll();
        if (calibrator.Outcome is not { } outcome) return null;
        var measured = _calibrating.Value;
        _calibrating = null;
        if (outcome.Succeeded) cache.Store(measured.Key, measured.Budget, Fixed, outcome);
        return Use(outcome);
    }

    WorkerLayout Use(CalibrationOutcome outcome)
    {
        Outcome = outcome;
        var findings = new DiagnosticList();
        outcome.Report(findings, where);
        foreach (var finding in findings.All) RLLog.Report(finding);
        return outcome.Layout;
    }
}
