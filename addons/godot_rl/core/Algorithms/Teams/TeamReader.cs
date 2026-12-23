using System;
using GodotRL.Data;
using GodotRL.State;
using GodotRL.Teams;
using GodotRL.Tensors;

namespace GodotRL.Algorithms.Teams;

/// <summary>
/// Turns team frames into what a critic reads (<see cref="TeamView"/>). It scales observations by their running mean and
/// standard deviation, per role and apart from the policies' own scaling, over the frames the critic learned from.
/// </summary>
public sealed class TeamReader : IStateful
{
    const float Clip = 10f, Epsilon = 1e-8f;

    readonly TeamSpec _spec;
    readonly RunningMeanStd[]? _scaling;
    readonly int _ownFirst;

    public TeamReader(TeamSpec spec, bool scales)
    {
        ArgumentNullException.ThrowIfNull(spec);
        _spec = spec;
        Encodings = new ActionEncoding[spec.Roles.Count];
        if (scales) _scaling = new RunningMeanStd[spec.Roles.Count];
        for (int r = 0; r < spec.Roles.Count; r++)
        {
            Encodings[r] = new ActionEncoding(spec.Roles[r].Actions);
            if (_scaling is not null) _scaling[r] = new RunningMeanStd(spec.Roles[r].Observation.TotalSize);
            if (r < spec.Own) _ownFirst += spec.Roles[r].Slots;
        }
    }

    internal ActionEncoding[] Encodings { get; }

    /// <summary>The scaling learns from every member that plays in <paramref name="frames"/>.</summary>
    public void Observe(StepTable frames)
    {
        ArgumentNullException.ThrowIfNull(frames);
        if (_scaling is null) return;
        for (int r = 0; r < _scaling.Length; r++)
        {
            int size = _scaling[r].Size, members = 0;
            var plays = frames.Column(_spec.Plays(r));
            var all = frames.Column(_spec.Observations(r));
            var seen = new float[all.Length];
            for (int m = 0; m < plays.Length; m++)
                if (plays[m] != 0) all.Slice(m * size, size).CopyTo(seen.AsSpan(members++ * size));
            _scaling[r].Update(seen, members);
        }
    }

    /// <summary>
    /// Row by row the frame <paramref name="rows"/> names, seen by the own role's member in that slot, or with
    /// <see cref="TeamColumns.None"/> by one that no longer plays.
    /// </summary>
    public TeamView Read(StepTable frames, ReadOnlySpan<int> rows, ReadOnlySpan<int> slots)
    {
        ArgumentNullException.ThrowIfNull(frames);
        int count = rows.Length, roles = _spec.Roles.Count;
        var observations = new Tensor[roles];
        var actions = new Tensor[roles];
        var plays = Tensor.Zeros(count, _spec.Slots);
        var viewer = Tensor.Zeros(count, _spec.Slots);
        using (var write = viewer.OpenWrite())
            for (int i = 0; i < count; i++)
                if (slots[i] != TeamColumns.None) write.Values[i * _spec.Slots + _ownFirst + slots[i]] = 1f;
        int first = 0;
        using var playing = plays.OpenWrite();
        for (int r = 0; r < roles; r++)
        {
            var role = _spec.Roles[r];
            int size = role.Observation.TotalSize, values = role.Actions.ValueSize, encoded = Encodings[r].Size;
            observations[r] = Tensor.Zeros(count, role.Slots, size);
            actions[r] = Tensor.Zeros(count, role.Slots, encoded);
            using var seen = observations[r].OpenWrite();
            using var done = actions[r].OpenWrite();
            for (int i = 0; i < count; i++)
            {
                var plays_ = frames.Row(_spec.Plays(r), rows[i]);
                var saw = frames.Row(_spec.Observations(r), rows[i]);
                var did = frames.Row(_spec.Actions(r), rows[i]);
                for (int s = 0; s < role.Slots; s++)
                {
                    if (plays_[s] == 0) continue;
                    playing.Values[i * _spec.Slots + first + s] = 1f;
                    Scale(r, saw.Slice(s * size, size), seen.Values.Slice((i * role.Slots + s) * size, size));
                    Encodings[r].Write(did.Slice(s * values, values), done.Values.Slice((i * role.Slots + s) * encoded, encoded));
                }
            }
            first += role.Slots;
        }
        return new TeamView(count, observations, actions, plays, viewer);
    }

    void Scale(int role, ReadOnlySpan<float> raw, Span<float> scaled)
    {
        if (_scaling is null)
        {
            raw.CopyTo(scaled);
            return;
        }
        var mean = _scaling[role].Mean;
        var variance = _scaling[role].Variance;
        for (int i = 0; i < raw.Length; i++)
            scaled[i] = Math.Clamp((float)((raw[i] - mean[i]) / Math.Sqrt(variance[i] + Epsilon)), -Clip, Clip);
    }

    public void Save(StateWriter w)
    {
        ArgumentNullException.ThrowIfNull(w);
        w.Long("scaled_roles", _scaling?.Length ?? 0);
        for (int r = 0; r < (_scaling?.Length ?? 0); r++) _scaling![r].Save(w.Child("role_" + r));
    }

    public void Load(StateReader r)
    {
        ArgumentNullException.ThrowIfNull(r);
        r.Long("scaled_roles");
        for (int i = 0; i < (_scaling?.Length ?? 0); i++) _scaling![i].Load(r.Child("role_" + i));
    }
}
