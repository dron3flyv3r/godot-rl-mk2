using System;
using System.Collections.Generic;
using GodotRL.Teams;
using GodotRL.Tensors;

namespace GodotRL.Algorithms.Teams;

/// <summary>
/// Teams as a critic reads them, one per row, each through the eyes of one member (the viewer), or of one that no longer
/// plays. Slots of all roles stand one after the other; an empty slot is zeros.
/// </summary>
public sealed class TeamView
{
    internal TeamView(int rows, IReadOnlyList<Tensor> observations, IReadOnlyList<Tensor> actions, Tensor plays, Tensor viewer)
    {
        (Rows, Observations, Actions, Plays, Viewer) = (rows, observations, actions, plays, viewer);
    }

    public int Rows { get; }
    /// <summary>Per role: [rows, slots, observation size].</summary>
    public IReadOnlyList<Tensor> Observations { get; }
    /// <summary>Per role: [rows, slots, <see cref="ActionEncoding.Size"/>].</summary>
    public IReadOnlyList<Tensor> Actions { get; }
    /// <summary>[rows, slots]: 1 where a member plays.</summary>
    public Tensor Plays { get; }
    /// <summary>[rows, slots]: 1 at the viewer; all zeros for one that no longer plays.</summary>
    public Tensor Viewer { get; }
}
