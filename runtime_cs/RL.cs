using System;
using System.Collections.Generic;
using Godot;
using GodotRL.Curriculum;
using GodotRL.Training;

namespace GodotRL;

/// <summary>C# entry points for game code.</summary>
public static class RL
{
    /// <summary>Headless training from a test scene: forwards to <see cref="TrainingLoop.Run"/>.</summary>
    public static TrainResult Train(IVectorEnv env, ITrainerFactory trainer, long totalSteps,
        IEnumerable<TrainingCallback>? callbacks = null) => TrainingLoop.Run(env, trainer, totalSteps, callbacks);

    /// <summary>The node's reproducible random stream (<c>node/&lt;path&gt;</c> under the run's seed).</summary>
    public static RandomNumberGenerator RngFor(Node node) => throw new NotImplementedException();

    /// <summary>The curriculum stage the node's agent is in; <see cref="StageRef.None"/> without one.</summary>
    public static StageRef GetLesson(Node node) => throw new NotImplementedException();
}
