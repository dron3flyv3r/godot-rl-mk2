using GodotRL.Algorithms;
using GodotRL.Data;
using GodotRL.Training;

namespace GodotRL.Distributed;

/// <summary>What the multi-process runtime reads from a trainer: how its store learns, and the size of its updates.</summary>
internal static class TrainerFacts
{
    /// <summary>The store's mode (a trainer of one's own may offer its store as a capability); on-policy when unknown.</summary>
    public static LearningMode LearningOf(ITrainer trainer) =>
        trainer.Get<ExperienceStore>()?.Learning ?? (trainer as AlgorithmTrainer)?.Store.Learning ?? LearningMode.OnPolicy;

    /// <summary>Steps per update (the setting), the step floor per agent, and the agents the trainer counts (0: unknown).</summary>
    public static (int StepsPerUpdate, int MinStepsPerAgent, int Agents) UpdateSizeOf(ITrainer trainer) =>
        trainer.Get<IUpdateSize>() is { } size
            ? (size.StepsPerUpdate, size.MinStepsPerAgent, size.Agents)
            : (trainer.StepsPerUpdate, 0, 0);
}
