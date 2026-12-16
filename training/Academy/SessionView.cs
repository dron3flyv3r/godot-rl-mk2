using GodotRL.Training;
using GodotRL.Training.Session;

namespace GodotRL.Academy;

/// <summary>What the status reports of one session: the session, its progress and description, and the shape it trains.</summary>
internal sealed record SessionView(TrainingSession Session, RunProgress Progress, RunDescription Description, int ObservationSize,
    int ActionBranches);
