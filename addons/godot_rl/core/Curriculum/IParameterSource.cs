using System.Collections.Generic;
using GodotRL.Keys;
using GodotRL.Training;

namespace GodotRL.Curriculum;

/// <summary>Single-answer contract: who chooses the task parameters.</summary>
[Exclusive("choose the task parameters", ExclusiveScope.Scene)]
public interface IParameterSource
{
    IParamController CreateController(CurriculumSetup setup);
    int StageCount => 0;
    string StageName(StageRef stage) => "";
    /// <summary>Play one stage: no revisits, ramps at their end.</summary>
    ParamTable? TableForStage(CurriculumSetup setup, StageRef stage) => null;
    /// <summary>Watch and Play draw from it.</summary>
    StageRef TestStage => StageRef.None;
    bool SaveAtCompletion => false;
    /// <summary>Null = every game metric.</summary>
    IReadOnlyList<Metric>? ControllerMetrics => null;
}
