using GodotRL.Training;

namespace GodotRL.Training.MultiProcess;

/// <summary>
/// <c>preview_during_update = PAUSE</c>, for one session: the learner's scene pauses in <see cref="BeforeUpdate"/> and
/// resumes in <see cref="AfterUpdate"/> (both run on the main thread), or when the session ends in the middle of an update.
/// </summary>
public sealed class PreviewPause(PreviewPauseGate gate) : TrainingCallback
{
    bool _holding;

    public override void BeforeUpdate(TrainingContext ctx)
    {
        if (_holding) return;
        _holding = true;
        gate.Hold();
    }

    public override void AfterUpdate(in UpdateInfo update, TrainingContext ctx) => Release();

    public override void OnFinished(FinishReason why, TrainingContext ctx) => Release();

    void Release()
    {
        if (!_holding) return;
        _holding = false;
        gate.Release();
    }
}
