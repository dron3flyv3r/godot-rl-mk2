using System;
using GodotRL.Algorithms.Teams;
using GodotRL.NN;
using GodotRL.NN.Layers;
using GodotRL.Teams;
using GodotRL.Tensors;

namespace GodotRL.Algorithms.Poca;

/// <summary>
/// Reads each member with its role's encoder and lets attention compare those that play. The value knows what every member
/// sees; the baseline also what every member but the viewer did.
/// </summary>
public sealed class MemberCritic : TeamCritic
{
    readonly TeamSpec _team;
    readonly int _units;
    readonly ModuleList<LinearLayer> _sees = new();
    readonly ModuleList<LinearLayer> _acts = new();
    readonly MemberAttention _attention;
    readonly LinearLayer _valueBody, _value, _baselineBody, _baseline;

    public MemberCritic(TeamSpec team, int units, int heads)
    {
        ArgumentNullException.ThrowIfNull(team);
        (_team, _units) = (team, units);
        foreach (var role in team.Roles)
        {
            int seen = role.Observation.TotalSize + 1;
            _sees.Add(new LinearLayer(seen, units, Ops.Relu));
            _acts.Add(new LinearLayer(seen + new ActionEncoding(role.Actions).Size, units, Ops.Relu));
        }
        _attention = new MemberAttention(units, heads);
        _valueBody = new LinearLayer(units, units, Ops.Relu);
        _value = new LinearLayer(units, 1);
        _baselineBody = new LinearLayer(units, units, Ops.Relu);
        _baseline = new LinearLayer(units, 1);
    }

    public override Tensor Values(TeamView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        return Judge(Encode(view, withActions: false), view, _valueBody, _value);
    }

    public override Tensor Baselines(TeamView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        var viewer = view.Viewer.Reshape(view.Rows, _team.Slots, 1);
        var members = Encode(view, withActions: false) * viewer + Encode(view, withActions: true) * (1f - viewer);
        return Judge(members, view, _baselineBody, _baseline);
    }

    Tensor Judge(Tensor members, TeamView view, LinearLayer body, LinearLayer value) =>
        value.Forward(body.Forward(_attention.Summarize(members, view.Plays))).Reshape(view.Rows);

    /// <summary>[rows, slots, units]: every role's slots, one after the other.</summary>
    Tensor Encode(TeamView view, bool withActions)
    {
        var roles = new Tensor[_team.Roles.Count];
        int first = 0;
        for (int r = 0; r < roles.Length; r++)
        {
            int slots = _team.Roles[r].Slots, members = view.Rows * slots;
            var saw = view.Observations[r].Reshape(members, -1);
            var asks = view.Viewer.SliceLast(first, slots).Reshape(members, 1);
            var encoded = withActions
                ? _acts[r].Forward(Tensor.Concat([saw, asks, view.Actions[r].Reshape(members, -1)]))
                : _sees[r].Forward(Tensor.Concat([saw, asks]));
            roles[r] = encoded.Reshape(view.Rows, slots * _units);
            first += slots;
        }
        return Tensor.Concat(roles).Reshape(view.Rows, _team.Slots, _units);
    }
}
