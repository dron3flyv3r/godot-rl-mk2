namespace GodotRL.Distributed.Calibration;

/// <summary>The answer of a <see cref="ICopyIsolationCheck"/>: whether physics or scripts of one game copy reach another.</summary>
public readonly record struct IsolationVerdict(bool Leaks, string Reason)
{
    public static IsolationVerdict Isolated => new(false, "");

    public static IsolationVerdict Leak(string reason) => new(true, reason);
}
