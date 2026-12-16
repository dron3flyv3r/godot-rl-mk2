using Godot;
using GodotRL.Curriculum;
using GodotRL.Training;

namespace GodotRL.Academy;

/// <summary>A session's updates, stage changes and end as the Academy's signals, each carrying the behavior resource.</summary>
internal sealed class AcademySignals(RLAcademy academy, Resource behavior, string runFolder) : TrainingCallback
{
    public override void AfterUpdate(in UpdateInfo update, TrainingContext ctx) =>
        academy.EmitSignal(RLAcademy.SignalName.UpdateFinished, behavior, update.Update);

    public override void OnStageChanged(StageRef stage, TrainingContext ctx) =>
        academy.EmitSignal(RLAcademy.SignalName.LessonChanged, behavior, stage.Index);

    public override void OnFinished(FinishReason why, TrainingContext ctx) =>
        academy.EmitSignal(RLAcademy.SignalName.TrainingFinished, behavior, runFolder);
}
