using Godot;
using GodotRL.Curriculum;
using GodotRL.Training;

namespace GodotRL.Academy;

/// <summary>A session's updates, stage changes and end as the engine's signals, each carrying the behavior resource.</summary>
internal sealed class AcademySignals(AcademyRunner academy, Resource behavior, string runFolder) : TrainingCallback
{
    public override void AfterUpdate(in UpdateInfo update, TrainingContext ctx) =>
        academy.EmitSignal(AcademyRunner.SignalName.UpdateFinished, behavior, update.Update, ctx.Episodes.MeanReward);

    public override void OnStageChanged(StageRef stage, TrainingContext ctx) =>
        academy.EmitSignal(AcademyRunner.SignalName.LessonChanged, behavior, stage.Index);

    public override void OnFinished(FinishReason why, TrainingContext ctx) =>
        academy.EmitSignal(AcademyRunner.SignalName.TrainingFinished, behavior, runFolder);
}
