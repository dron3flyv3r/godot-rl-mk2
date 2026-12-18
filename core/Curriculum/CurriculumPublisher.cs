using System;
using GodotRL.Training;

namespace GodotRL.Curriculum;

/// <summary>
/// Publishes a <see cref="SyncedCurriculum"/>'s table whenever it may have changed: when training starts (a resumed
/// lesson), after every update (a lesson change, a ramp's step), on a lesson change and about once a second (a pin or an
/// override set between updates). A module's own curriculum callback extends it and calls the base hooks.
/// </summary>
public class CurriculumPublisher : TrainingCallback
{
    readonly SyncedCurriculum _curriculum;

    public CurriculumPublisher(SyncedCurriculum curriculum)
    {
        ArgumentNullException.ThrowIfNull(curriculum);
        _curriculum = curriculum;
    }

    public override void OnTrainingStarted(TrainingContext ctx) => _curriculum.PublishChanges();
    public override void AfterUpdate(in UpdateInfo update, TrainingContext ctx) => _curriculum.PublishChanges();
    public override void OnStageChanged(StageRef stage, TrainingContext ctx) => _curriculum.PublishChanges();
    public override void OnPoll(TrainingContext ctx) => _curriculum.PublishChanges();
}
