using System;

namespace GodotRL.Distributed.Layout;

/// <summary>How a run spreads: worker processes, and game copies in each (an <c>RLArenaCopies</c> node's count on workers).</summary>
public readonly record struct WorkerLayout
{
    public WorkerLayout(int workers, int copiesPerWorker)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(workers, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(copiesPerWorker, 1);
        Workers = workers;
        CopiesPerWorker = copiesPerWorker;
    }

    public int Workers { get; }
    public int CopiesPerWorker { get; }

    /// <summary>Every agent of the run, when each game copy holds <paramref name="agentsPerCopy"/>.</summary>
    public int Agents(int agentsPerCopy) => checked(Workers * CopiesPerWorker * agentsPerCopy);

    public override string ToString() => $"{Workers} × {CopiesPerWorker}";
}
