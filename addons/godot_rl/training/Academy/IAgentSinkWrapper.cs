using GodotRL.Bridge;
using GodotRL.Training;

namespace GodotRL.Academy;

/// <summary>
/// A route that puts its own sink around the sink of each session whose agents collect steps (<see cref="SceneDrive.Collect"/>),
/// to see or replace what the agents do before the session does (a calibration trial's isolation probe). The Academy asks
/// the run's route for it when it builds a session; a route without it changes nothing.
/// </summary>
internal interface IAgentSinkWrapper
{
    IAgentSink Wrap(TrainingSession session, IAgentSink sink, AgentStepper stepper);
}
