using GodotRL.Distributed.Status;
using GodotRL.Training;

namespace GodotRL.Training.MultiProcess.Integration;

/// <summary>A learner's route with the status the learner keeps current (what the Live page and run.json report).</summary>
internal readonly record struct LearnerSide(IUpdateRoute Route, LearnerStatus Status);
