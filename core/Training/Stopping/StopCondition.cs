namespace GodotRL.Training.Stopping;

/// <summary>
/// A question a session asks after every progress reading and about once a second of wall time: should training end
/// now? <see cref="Check"/> reads the run through the context and answers with the reason to stop, or null to go on.
/// <see cref="StopWhen"/> asks it during a session; <see cref="AllOf"/> and <see cref="AnyOf"/> combine conditions.
/// <para>A condition may keep state between checks. Count with <c>ctx.Clock</c>, not with calls (polls ask too). The
/// state is not saved in a checkpoint: a resumed run starts it afresh. A rule that needs other hooks, or state that
/// survives a resume, is a <see cref="TrainingCallback"/> that calls <c>ctx.Finish</c>.</para>
/// </summary>
public abstract class StopCondition
{
    /// <summary>What the run's record calls this condition (<c>Finish.ByType</c>): its type's name unless overridden.</summary>
    public virtual string Name => GetType().Name;

    /// <summary>The reason to end training now ("reached reward 0.95 (target 0.9)"), or null to go on.</summary>
    public abstract string? Check(TrainingContext ctx);
}
