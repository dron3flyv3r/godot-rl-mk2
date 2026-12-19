using System;
using GodotRL.Diagnostics;
using GodotRL.Distributed.Layout;

namespace GodotRL.Distributed.Calibration;

/// <summary>
/// The Auto layout: the cached one when it is valid for the request, else a calibration (the first Auto run, a stale cache,
/// or a <see cref="Recalibrate"/> request). <see cref="Layout"/> returns null while it measures and drives it, so a host
/// that asks once per tick until it gets a layout (the learner's route) needs nothing else. A successful calibration is
/// cached; a failed one gives one process (<c>1 × 1</c>), is not cached and says why in <see cref="Failure"/>. Each
/// measured outcome is reported once (<see cref="CalibrationOutcome.Report"/>: <see cref="CalibrationFailed"/>, or what
/// the copy-isolation check found). <paramref name="allowLargerUpdates"/> (<c>RLMultiProcess.allow_larger_updates</c>)
/// lets it pick a layout that raises an update past its behaviors' Steps per update. Disposing it ends a calibration that
/// still runs (its trial workers are stopped).
/// </summary>
public sealed class CalibratingLayoutSource(LayoutCache cache, LayoutCalibrator calibrator, bool allowLargerUpdates = false) : ILayoutSource, IDisposable
{
    public static readonly DiagnosticCode CalibrationFailed = new("multiprocess.calibration_failed", Severity.Warning,
        "Calibration could not measure the machine, so Auto uses one worker with one copy.",
        "Read the reason in the message (a trial worker did not start or exited); fix it and recalibrate from the Train menu, or set the layout by hand on the RLMultiProcess node.");

    bool _recalibrate;
    LayoutRequest? _calibrating;

    public LayoutCache Cache => cache;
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
        var budget = request.Budget with { AllowLargerUpdates = request.Budget.AllowLargerUpdates || allowLargerUpdates };
        if (_calibrating is null)
        {
            if (!_recalibrate && cache.Find(request.Key, budget) is { } cached && calibrator.Settings.Holds(cached.Layout))
            {
                cached.ApplyTo(calibrator.Status);
                return (Outcome = cached).Layout;
            }
            _recalibrate = false;
            cache.Forget(request.Key.Scene);
            _calibrating = request with { Budget = budget };
            calibrator.Start(budget);
        }
        calibrator.Poll();
        if (calibrator.Outcome is not { } outcome) return null;
        var measured = _calibrating.Value;
        _calibrating = null;
        if (outcome.Succeeded) cache.Store(measured.Key, measured.Budget, outcome);
        var findings = new DiagnosticList();
        outcome.Report(findings, measured.Key.Scene);
        foreach (var finding in findings.All) RLLog.Report(finding);
        return (Outcome = outcome).Layout;
    }
}
