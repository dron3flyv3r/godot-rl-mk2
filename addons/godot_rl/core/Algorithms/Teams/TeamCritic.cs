using GodotRL.NN;
using GodotRL.Tensors;

namespace GodotRL.Algorithms.Teams;

/// <summary>
/// Judges a team as one of its members sees it: what will I and my team still earn? For a viewer that no longer plays, what
/// will the team still earn. Training only: it is never part of a model.
/// </summary>
public abstract class TeamCritic : Module
{
    /// <summary>[rows].</summary>
    public abstract Tensor Values(TeamView view);

    /// <summary>
    /// [rows]: what to expect when the viewer's own action is not known but the others' are, so what is left of the return is
    /// the viewer's part in it. Null when the critic makes no such difference.
    /// </summary>
    public virtual Tensor? Baselines(TeamView view) => null;
}
