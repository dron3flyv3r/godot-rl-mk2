using System;

namespace GodotRL.Training;

/// <summary>
/// An <see cref="IEvaluationRunner"/> filled once its session exists. A runner often needs its session (to hand it
/// results) or what the route knows of it (its behavior handle), but <see cref="SessionOptions.Evaluation"/> is given
/// before the session is built: give this slot there, then <see cref="Fill"/> it with the real runner before the session
/// begins. It owns that runner: disposing the slot disposes it.
/// </summary>
public sealed class EvaluationSlot : IEvaluationRunner, IDisposable
{
    public IEvaluationRunner? Runner { get; private set; }

    public void Fill(IEvaluationRunner runner)
    {
        ArgumentNullException.ThrowIfNull(runner);
        if (Runner is not null) throw new InvalidOperationException("The evaluation slot is already filled.");
        Runner = runner;
    }

    public void Start(State.PolicySnapshot snapshot, int episodes) =>
        (Runner ?? throw new InvalidOperationException("The evaluation slot was never filled; fill it before its session begins.")).Start(snapshot, episodes);

    public void Cancel() => Runner?.Cancel();

    public void Poll() => Runner?.Poll();

    public void Dispose() => (Runner as IDisposable)?.Dispose();
}
