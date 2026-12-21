using System;
using System.Diagnostics;

namespace GodotRL.Training.Session;

/// <summary>Collection clock (paused during updates) and steps per second.</summary>
public sealed class SpeedMeter
{
    readonly Stopwatch _collecting = new();
    long _stepsAtSample;

    public void Resume() => _collecting.Start();
    public void Pause() => _collecting.Stop();

    /// <summary>Steps per second of collection time since the last sample; the clock restarts from here.</summary>
    public float Sample(long steps)
    {
        double seconds = Math.Max(_collecting.Elapsed.TotalSeconds, 1e-6);
        float perSecond = (float)((steps - _stepsAtSample) / seconds);
        _stepsAtSample = steps;
        bool running = _collecting.IsRunning;
        _collecting.Reset();
        if (running) _collecting.Start();
        return perSecond;
    }
}
