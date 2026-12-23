using System.Collections.Generic;
using GodotRL.Curriculum;
using GodotRL.Data;
using GodotRL.Training;

namespace GodotRL.Academy;

/// <summary>What the modules give one behavior's session.</summary>
internal sealed record SessionComponents(CurriculumDriver? Curriculum, IProgressRanking? Ranking,
    IReadOnlyList<(TrainingCallback Callback, string Label)> Callbacks, IReadOnlyList<StepTransform> Transforms)
{
    /// <summary>How the session evaluates; null: progress from training episodes.</summary>
    public EvaluationPlan? Evaluation { get; init; }
    /// <summary>The trained model a new run begins with; null: from nothing.</summary>
    public StartModelFile? Start { get; init; }
}
