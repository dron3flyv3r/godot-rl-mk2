using System.Collections.Generic;

namespace GodotRL.Distributed.Sync;

/// <summary>
/// One round as the learner tracks it: the learner's version, the live workers it waits for, and the steps each sent.
/// The learner owns and fills it; a <see cref="SyncStrategy"/> only reads it.
/// </summary>
public sealed class SyncRound
{
    readonly SortedDictionary<int, int> _stepsByWorker = new();

    public int Round { get; internal set; }
    public int LearnerVersion { get; internal set; }
    public bool UpdateRunning { get; internal set; }
    /// <summary>The live workers this round waits for, in id order.</summary>
    public IReadOnlyCollection<int> Expected => _expected;
    public IReadOnlyDictionary<int, int> StepsByWorker => _stepsByWorker;
    public int StepsIn { get; private set; }

    readonly SortedSet<int> _expected = new();

    public bool HasFragmentFrom(int worker) => _stepsByWorker.ContainsKey(worker);

    internal void Expect(int worker) => _expected.Add(worker);

    /// <summary>A worker was lost: the round no longer waits for it, and drops what it sent.</summary>
    internal void Drop(int worker)
    {
        _expected.Remove(worker);
        if (_stepsByWorker.Remove(worker, out int steps)) StepsIn -= steps;
    }

    internal void Add(int worker, int steps)
    {
        _stepsByWorker[worker] = _stepsByWorker.GetValueOrDefault(worker) + steps;
        StepsIn += steps;
    }

    internal void Next(int learnerVersion)
    {
        Round++;
        LearnerVersion = learnerVersion;
        _stepsByWorker.Clear();
        StepsIn = 0;
    }
}
