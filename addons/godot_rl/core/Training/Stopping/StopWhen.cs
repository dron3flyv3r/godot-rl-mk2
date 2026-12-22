using System;

namespace GodotRL.Training.Stopping;

/// <summary>
/// The callback that ends the run once its stop condition answers with a reason.
/// <para>Asks after every progress reading and on every poll. <c>Finish.By</c> is this callback's label (the condition's name unless one is given), <c>Finish.ByType</c> the condition's name.</para>
/// </summary>
public sealed class StopWhen : TrainingCallback
{
    /// <summary>Ends the run when <paramref name="condition"/> is met.</summary>
    public StopWhen(StopCondition condition) => Condition = condition ?? throw new ArgumentNullException(nameof(condition));

    /// <summary>The condition asked.</summary>
    public StopCondition Condition { get; }

    /// <summary>The condition's name.</summary>
    public override string Label => Condition.Name;

    public override void OnProgress(in ProgressReading progress, TrainingContext ctx) => Ask(ctx);
    public override void OnPoll(TrainingContext ctx) => Ask(ctx);

    void Ask(TrainingContext ctx)
    {
        if (Condition.Check(ctx) is { } reason) ctx.Finish(FinishKind.StopCondition, reason, Condition.Name);
    }
}
