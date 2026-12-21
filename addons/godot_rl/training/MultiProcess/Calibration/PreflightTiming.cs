using System;
using Godot;
using GodotRL.Bridge;
using GodotRL.Diagnostics;
using GodotRL.Distributed.Calibration;

namespace GodotRL.MultiProcess.Calibration;

/// <summary>
/// The scene check's timing split: how much of each tick the game itself takes against the policy's inference, measured on
/// the check's own steps (no calibration, so the check stays quick). The tick's time is Godot's physics-process monitor; the
/// inference time is summed by <see cref="TimedSink"/> around every decision. <see cref="Report"/> gives the advice
/// (<see cref="WorkerSuggestion"/>) once, when the run has no <c>RLMultiProcess</c>; it never switches anything on.
/// </summary>
internal sealed class PreflightTiming
{
    long _lastFrame = -1;
    int _ticks;
    double _tickSeconds;
    double _inferenceSeconds;
    bool _reported;

    public IAgentSink Wrap(IAgentSink sink) => new TimedSink(sink, this);

    /// <summary>Once per tick (the first sink to close its phase counts it): reads the physics time of the tick just ended.</summary>
    public void CountTick()
    {
        long frame = (long)Engine.GetPhysicsFrames();
        if (frame == _lastFrame) return;
        _lastFrame = frame;
        _ticks++;
        _tickSeconds += Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess);
    }

    public void AddInference(TimeSpan time) => _inferenceSeconds += time.TotalSeconds;

    public StepTiming Timing => _ticks == 0 ? default : new StepTiming(_tickSeconds / _ticks, _inferenceSeconds / _ticks, _ticks);

    public void Report(DiagnosticList diagnostics)
    {
        if (_reported) return;
        _reported = true;
        WorkerSuggestion.Advise(Timing, System.Environment.ProcessorCount, diagnostics);
    }
}
