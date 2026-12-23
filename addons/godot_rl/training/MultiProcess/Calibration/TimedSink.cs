using System;
using System.Diagnostics;
using GodotRL.Bridge;
using GodotRL.Curriculum;
using GodotRL.Keys;
using GodotRL.Training;

namespace GodotRL.MultiProcess.Calibration;

/// <summary>An agent sink that times its inner sink's decisions (the policy's inference) for <see cref="PreflightTiming"/>.</summary>
internal sealed class TimedSink(IAgentSink inner, PreflightTiming timing) : IAgentSink
{
    public IAgentSink Inner => inner;
    public AgentShape Shape => inner.Shape;

    public void StepClosed(int agent, float reward, StepOutcome outcome, ReadOnlySpan<float> finalObservation) =>
        inner.StepClosed(agent, reward, outcome, finalObservation);

    public void ClosePhaseDone()
    {
        timing.CountTick();
        inner.ClosePhaseDone();
    }

    public void EpisodeEnded(in EpisodeSummary episode) => inner.EpisodeEnded(episode);

    public void Decide(DecisionRows rows)
    {
        long began = Stopwatch.GetTimestamp();
        inner.Decide(rows);
        timing.AddInference(Stopwatch.GetElapsedTime(began));
    }

    public void Record(int agent, Metric metric, float value, TableVersion version) => inner.Record(agent, metric, value, version);

    public void Departed(int agent) => inner.Departed(agent);
}
