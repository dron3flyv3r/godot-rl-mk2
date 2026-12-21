using System;
using GodotRL.State;

namespace GodotRL.Algorithms;

/// <summary>
/// Total steps, updates and the clock knobs were last advanced to, saved with the trainer; registered last, so
/// <see cref="Loaded"/> runs after every part loaded.
/// </summary>
internal sealed class TrainerCounters : IStateful
{
    public long TotalSteps;
    public int Updates;
    public AlgorithmHost? Host;
    public Action? Loaded;

    public void Save(StateWriter w)
    {
        w.Long("total_steps", TotalSteps);
        w.Long("updates", Updates);
        w.Long("clock_steps", Host!.Clock.Steps);
        w.Long("clock_updates", Host.Clock.Updates);
    }

    public void Load(StateReader r)
    {
        TotalSteps = r.Long("total_steps");
        Updates = checked((int)r.Long("updates"));
        Host!.Clock = Host.Clock with { Steps = r.Long("clock_steps"), Updates = checked((int)r.Long("clock_updates")) };
        Loaded?.Invoke();
    }
}
