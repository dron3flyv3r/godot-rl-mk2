using System;
using GodotRL.Bridge;
using GodotRL.Curriculum;
using GodotRL.Keys;
using GodotRL.Observations;
using GodotRL.Training;

namespace GodotRL.Academy;

/// <summary>
/// A learner's preview (<see cref="SceneDrive.Preview"/>): the behavior's agents act with the newest weights, loaded into
/// an inference policy of their own after each update, and nothing they do reaches the trainer (the learner trains only
/// on workers' steps, so the preview can never change the run). Step 5, part P2.
/// </summary>
internal sealed class PreviewSink : IAgentSink
{
    public PreviewSink(TrainingSession session, ObservationSpec observation)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(observation);
        throw new NotImplementedException("PreviewSink: step 5, part P2.");
    }

    public AgentShape Shape => throw new NotImplementedException();
    public void StepClosed(int agent, float reward, StepOutcome outcome, ReadOnlySpan<float> finalObservation) => throw new NotImplementedException();
    public void ClosePhaseDone() => throw new NotImplementedException();
    public void EpisodeEnded(in EpisodeSummary episode) => throw new NotImplementedException();
    public void Decide(DecisionRows rows) => throw new NotImplementedException();
    public void Record(Metric metric, float value, TableVersion version) => throw new NotImplementedException();
    public void Departed(int agent) => throw new NotImplementedException();
}
