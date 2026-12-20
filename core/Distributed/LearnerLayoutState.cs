using System;
using GodotRL.Distributed.Layout;
using GodotRL.State;

namespace GodotRL.Distributed;

/// <summary>
/// The learner's layout in the run's state (a module registers it in <c>RunSetup.State</c>): saved at every checkpoint
/// once the layout is known, with how many times the run was resumed, and on resume handed back to the learner
/// (<see cref="Learner.Resumes"/>), which gives the workers fresh seeds and marks the run not reproducible when the resumed
/// run spreads another way (another Auto pick, a Train menu pick, a changed node).
/// </summary>
public sealed class LearnerLayoutState : IStateful
{
    const string Workers = "workers", Copies = "copies", Resume = "resume";

    readonly Learner _learner;

    public LearnerLayoutState(Learner learner)
    {
        ArgumentNullException.ThrowIfNull(learner);
        _learner = learner;
    }

    public void Save(StateWriter w)
    {
        ArgumentNullException.ThrowIfNull(w);
        if (_learner.Status.Layout is not { } layout) return;
        w.Long(Workers, layout.Workers);
        w.Long(Copies, layout.CopiesPerWorker);
        w.Long(Resume, _learner.Resume);
    }

    /// <summary>
    /// A saved layout reaches the learner, with the next resume number; a state saved before the layout was known holds none.
    /// </summary>
    public void Load(StateReader r)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (!r.Has(Workers) || !r.Has(Copies)) return;
        long workers = r.Long(Workers), copies = r.Long(Copies);
        if (workers is < 1 or > int.MaxValue || copies is < 1 or > int.MaxValue)
        {
            r.Diagnostics.Error(StateReader.SizeMismatch, Workers, $"The saved layout {workers} × {copies} is not a layout.");
            return;
        }
        long resume = r.Has(Resume) ? r.Long(Resume) : 0;
        if (resume is < 0 or >= int.MaxValue)
        {
            r.Diagnostics.Error(StateReader.SizeMismatch, Resume, $"The saved resume count {resume} is not a count.");
            return;
        }
        _learner.Resumes(new WorkerLayout((int)workers, (int)copies), (int)resume + 1);
    }
}
