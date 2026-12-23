using GodotRL.Algorithms.Teams;
using GodotRL.NN.Layers;
using GodotRL.Teams;
using GodotRL.Tensors;

namespace GodotRL.Algorithms.Mappo;

/// <summary>A plain network over every slot of the team side by side: what each member sees, who plays and who asks.</summary>
public sealed class SlotCritic : TeamCritic
{
    readonly LinearLayer _first, _second, _value;

    public SlotCritic(TeamSpec team, int units)
    {
        System.ArgumentNullException.ThrowIfNull(team);
        int inputs = 2 * team.Slots;
        foreach (var role in team.Roles) inputs += role.Slots * role.Observation.TotalSize;
        _first = new LinearLayer(inputs, units, Ops.Tanh);
        _second = new LinearLayer(units, units, Ops.Tanh);
        _value = new LinearLayer(units, 1);
    }

    public override Tensor Values(TeamView view)
    {
        System.ArgumentNullException.ThrowIfNull(view);
        var parts = new Tensor[view.Observations.Count + 2];
        for (int r = 0; r < view.Observations.Count; r++) parts[r] = view.Observations[r].Reshape(view.Rows, -1);
        (parts[^2], parts[^1]) = (view.Plays, view.Viewer);
        return _value.Forward(_second.Forward(_first.Forward(Tensor.Concat(parts)))).Reshape(view.Rows);
    }
}
