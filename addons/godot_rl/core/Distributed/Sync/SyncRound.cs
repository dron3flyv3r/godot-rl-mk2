using System.Collections.Generic;

namespace GodotRL.Distributed.Sync;

/// <summary>
/// One round as the learner tracks it: its number, the learner's version, the live workers it waits for, and the steps
/// each sent. The learner owns and fills it; a <see cref="SyncStrategy"/> only reads it. Synchronous rounds are numbered
/// from the version the run started at; a streamed run counts one round per update. Behaviors that sync by rounds share the round's number; each has its own steps here. Reading it allocates nothing (the
/// learner's strategy asks every tick).
/// </summary>
public sealed class SyncRound
{
    readonly Dictionary<int, int> _stepsByWorker = new();
    readonly List<int> _expected = new();

    public int Round { get; internal set; }
    public int LearnerVersion { get; internal set; }
    public bool UpdateRunning { get; internal set; }
    /// <summary>Whether the trainer's own store says an update may run now (its cadence, a replay store's warm-up).</summary>
    public bool TrainerReady { get; internal set; }
    /// <summary>The live workers this round waits for, in id order.</summary>
    public IReadOnlyCollection<int> Expected => _expected;
    public IReadOnlyDictionary<int, int> StepsByWorker => _stepsByWorker;
    public int StepsIn { get; private set; }

    public bool HasFragmentFrom(int worker) => _stepsByWorker.ContainsKey(worker);

    public bool Expects(int worker) => _expected.BinarySearch(worker) >= 0;

    /// <summary>How many of the expected workers sent their fragment.</summary>
    public int FragmentsIn { get; private set; }

    internal void Expect(int worker)
    {
        int at = _expected.BinarySearch(worker);
        if (at >= 0) return;
        _expected.Insert(~at, worker);
        if (_stepsByWorker.ContainsKey(worker)) FragmentsIn++;
    }

    /// <summary>A worker was lost: the round no longer waits for it, and drops what it sent.</summary>
    internal void Drop(int worker)
    {
        bool expected = _expected.Remove(worker);
        if (!_stepsByWorker.Remove(worker, out int steps)) return;
        StepsIn -= steps;
        if (expected) FragmentsIn--;
    }

    internal void Add(int worker, int steps)
    {
        if (_stepsByWorker.TryGetValue(worker, out int before)) _stepsByWorker[worker] = before + steps;
        else
        {
            _stepsByWorker[worker] = steps;
            if (_expected.BinarySearch(worker) >= 0) FragmentsIn++;
        }
        StepsIn += steps;
    }

    /// <summary>The next round: nothing in yet; the same workers expected.</summary>
    internal void Next(int learnerVersion)
    {
        Round++;
        LearnerVersion = learnerVersion;
        _stepsByWorker.Clear();
        StepsIn = 0;
        FragmentsIn = 0;
    }

    /// <summary>Round <paramref name="round"/> begins: nothing in yet, and no worker expected until the learner says.</summary>
    internal void Start(int round, int learnerVersion)
    {
        Round = round;
        LearnerVersion = learnerVersion;
        _stepsByWorker.Clear();
        _expected.Clear();
        StepsIn = 0;
        FragmentsIn = 0;
    }
}
