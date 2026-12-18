using System;
using GodotRL.Diagnostics;
using GodotRL.Distributed.Layout;

namespace GodotRL.Distributed.Calibration;

/// <summary>
/// The Auto layout: the cached one when it is valid for the key, else a calibration (the first Auto run, a stale cache, or
/// a <see cref="Recalibrate"/> request). <see cref="Layout"/> returns null while it measures and drives it, so a host that
/// asks once per tick until it gets a layout needs nothing else. A successful calibration is cached; a failed one gives one
/// process (<c>1 × 1</c>), is not cached, and says why in <see cref="Failure"/>.
/// </summary>
public sealed class CalibratingLayoutSource(LayoutCache cache, LayoutCalibrator calibrator) : ILayoutSource
{
    public static readonly DiagnosticCode CalibrationFailed = new("multiprocess.calibration_failed", Severity.Warning,
        "Calibration could not measure the machine, so Auto uses one worker with one copy.",
        "Read the reason in the message (a trial worker did not start or exited); fix it and recalibrate from the Live page, or set the layout by hand on the RLMultiProcess node.");

    bool _recalibrate;
    LayoutKey? _calibrating;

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

    public WorkerLayout? Layout(LayoutKey key)
    {
        if (Outcome is not null) return Outcome.Layout;
        if (_calibrating is null)
        {
            if (!_recalibrate && cache.Find(key) is { } cached)
            {
                cached.ApplyTo(calibrator.Status);
                return (Outcome = cached).Layout;
            }
            _recalibrate = false;
            cache.Forget(key.Scene);
            _calibrating = key;
            calibrator.Start();
        }
        calibrator.Poll();
        if (calibrator.Outcome is not { } outcome) return null;
        if (outcome.Succeeded) cache.Store(_calibrating.Value, outcome);
        _calibrating = null;
        return (Outcome = outcome).Layout;
    }
}
