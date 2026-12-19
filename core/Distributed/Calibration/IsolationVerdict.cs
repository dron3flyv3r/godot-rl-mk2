namespace GodotRL.Distributed.Calibration;

/// <summary>
/// The answer of the copy-isolation check (<see cref="CopyIsolation"/>): whether the physics or scripts of one game copy
/// reach another, and why it thinks so. Only <see cref="IsolationState.Leaks"/> keeps a layout to one copy per worker.
/// </summary>
public readonly record struct IsolationVerdict(IsolationState State, string Reason)
{
    public bool Leaks => State == IsolationState.Leaks;

    public static IsolationVerdict Unchecked => new(IsolationState.Unchecked, "");

    public static IsolationVerdict Isolated => new(IsolationState.Isolated, "");

    public static IsolationVerdict Leak(string reason) => new(IsolationState.Leaks, reason);

    public static IsolationVerdict Inconclusive(string reason) => new(IsolationState.Inconclusive, reason);
}
