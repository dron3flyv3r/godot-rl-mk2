using System;
using Godot;
using GodotRL.Training.Academy;

namespace GodotRL.Training;

/// <summary>
/// Trains the behaviors of the agents in its scene. Delegates to <see cref="EngineSpeed"/>,
/// <see cref="AgentRegistry"/> and <see cref="SessionSet"/>; runs before game code (priority -1).
/// </summary>
[GlobalClass]
public partial class RLAcademy : Node
{
    [Export(PropertyHint.Range, "0,100000000,1000")] public long TotalSteps { get; set; } = 1_000_000;
    [Export(PropertyHint.Range, "1,100,1")] public float TimeScale { get; set; } = 1f;
    [Export] public long Seed { get; set; }
    [Export(PropertyHint.Dir)] public string RunsFolder { get; set; } = "user://runs";

    [Signal] public delegate void UpdateFinishedEventHandler(string behavior, int update);
    [Signal] public delegate void TrainingFinishedEventHandler(string behavior, string runFolder);
    [Signal] public delegate void LessonChangedEventHandler(string behavior, int lesson);

    public RLAcademy() => ProcessPhysicsPriority = -1;

    public void StopTraining() => throw new NotImplementedException();
    public void RequestCheckpoint() => throw new NotImplementedException();
    public void SetTimeScale(float scale) => throw new NotImplementedException();
}
