namespace GodotRL.Training.Stopping;

/// <summary>
/// Answers one question during training: should the run end now? Give it to a <c>StopWhen</c>.
/// <para>Asked after every progress reading and about once a second of wall time. <see cref="AllOf"/> and <see cref="AnyOf"/> combine conditions.
/// A condition may keep state between checks. Count with <c>ctx.Clock</c>, not with calls (polls ask too). The
/// state is not saved in a checkpoint: a resumed run starts it afresh. A rule that needs other hooks, or state that
/// survives a resume, is a <see cref="TrainingCallback"/> that calls <c>ctx.Finish</c>.</para>
/// </summary>
public abstract class StopCondition
{
    /// <summary>
    /// The name the run's record uses: the type's name unless overridden.
    /// <para>What the run's record calls this condition (<c>Finish.ByType</c>): its type's name unless overridden.</para>
    /// </summary>
    public virtual string Name => GetType().Name;

    /// <summary>
    /// The reason to end training now, or null to go on.
    /// <para>The reason to end training now ("reached reward 0.95 (target 0.9)"), or null to go on.</para>
    /// </summary>
    public abstract string? Check(TrainingContext ctx);
}
