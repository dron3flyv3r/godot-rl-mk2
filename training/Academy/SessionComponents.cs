using System.Collections.Generic;
using GodotRL.Curriculum;
using GodotRL.Data;
using GodotRL.Training;

namespace GodotRL.Academy;

/// <summary>What the modules give one behavior's session.</summary>
internal sealed record SessionComponents(CurriculumDriver? Curriculum, IProgressRanking? Ranking,
    IReadOnlyList<(TrainingCallback Callback, string Label)> Callbacks, IReadOnlyList<StepTransform> Transforms);
