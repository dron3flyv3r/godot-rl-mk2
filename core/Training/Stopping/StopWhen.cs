using System;

namespace GodotRL.Training.Stopping;

/// <summary>
/// The callback that asks a <see cref="StopCondition"/> after every progress reading and on every poll, and ends the
/// session (<see cref="FinishKind.StopCondition"/>) once it answers with a reason. The run's record names the
/// condition: <c>Finish.By</c> is this callback's label (the condition's name unless one is given when it is added),
/// <c>Finish.ByType</c> the condition's name.
/// </summary>
public sealed class StopWhen : TrainingCallback
{
    public StopWhen(StopCondition condition) => Condition = condition ?? throw new ArgumentNullException(nameof(condition));

    public StopCondition Condition { get; }

    public override string Label => Condition.Name;

    public override void OnProgress(in ProgressReading progress, TrainingContext ctx) => Ask(ctx);
    public override void OnPoll(TrainingContext ctx) => Ask(ctx);

    void Ask(TrainingContext ctx)
    {
        if (Condition.Check(ctx) is { } reason) ctx.Finish(FinishKind.StopCondition, reason, Condition.Name);
    }
}
