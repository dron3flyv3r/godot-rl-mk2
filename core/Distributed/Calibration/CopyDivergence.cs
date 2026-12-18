namespace GodotRL.Distributed.Calibration;

/// <summary>
/// Where two copy traces first part (<see cref="CopyIsolation.FirstDivergence"/>): the copies node and agent, the decision,
/// and what differed there.
/// </summary>
public readonly record struct CopyDivergence(string Copies, string Agent, int Decision, string What)
{
    public string Describe() => Decision >= 0
        ? $"agent {Agent} of {Copies} first differed at its decision {Decision + 1} ({What})"
        : $"agent {Agent} of {Copies}: {What}";
}
