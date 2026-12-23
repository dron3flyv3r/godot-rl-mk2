using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Godot;
using GodotRL.SelfPlay;
using GodotRL.Curriculum;
using GodotRL.Keys;
using GodotRL.Training;

namespace GodotRL.Bridge;

/// <summary>
/// The GDScript agent group: the GDScript stepper (created by the first GDScript agent, found under
/// <c>RLContract.Meta.GdStepper</c>) driven from C#, one <c>Call</c> per phase per tick for every GDScript agent,
/// never one per agent. Each call returns a packed Array the GDScript side reuses; this proxy reads each column
/// once into the stepper's typed buffers (columns by <see cref="CloseSlot"/>, <see cref="DecisionSlot"/>,
/// <see cref="RecordSlot"/>). A game metric's records carry the id its declaration got (its place among the
/// declarations since <see cref="TakeOver"/>); reward source names resolve once per name through
/// <see cref="WireKeys"/>.
/// </summary>
internal sealed class GdStepperProxy : IAgentGroup
{
    static GdStepperProxy? s_current;

    readonly Node _stepper;
    readonly List<GdAgentProxy?> _byIndex = new();
    readonly List<IAgent> _live = new();
    readonly List<SourceTotal> _sources = new();
    /// <summary>The declared metrics in declaration order since the last take-over: a record's metric id indexes it.</summary>
    readonly List<Metric?> _metricsById = new();
    float[] _actions = new float[64];
    int _version = -1;

    GdStepperProxy(Node stepper) => _stepper = stepper;

    /// <summary>Null when no GDScript agent has registered.</summary>
    public static GdStepperProxy? Find()
    {
        if (s_current is not null && GodotObject.IsInstanceValid(s_current._stepper)) return s_current;
        if (!Engine.Singleton.HasMeta(RLContract.Meta.GdStepper)) return null;
        if (Engine.Singleton.GetMeta(RLContract.Meta.GdStepper).AsGodotObject() is not Node stepper || !GodotObject.IsInstanceValid(stepper))
            return null;
        return s_current = new GdStepperProxy(stepper);
    }

    /// <summary>The GDScript stepper's agent version (one <c>Call</c>); the agent list is re-read when it changed.</summary>
    public int Version
    {
        get
        {
            Refresh();
            return _version;
        }
    }

    /// <summary>The C# stepper drives it from now on; the GDScript stepper stops ticking itself.</summary>
    public void TakeOver()
    {
        _metricsById.Clear();
        _stepper.Call(RLContract.Stepper.SetDrivenExternally, true);
    }

    /// <summary>The GDScript stepper ticks itself again.</summary>
    public void GiveBack()
    {
        if (GodotObject.IsInstanceValid(_stepper)) _stepper.Call(RLContract.Stepper.SetDrivenExternally, false);
    }

    public IReadOnlyList<IAgent> Agents
    {
        get
        {
            Refresh();
            return _live;
        }
    }

    public IAgent? AgentAt(int groupIndex)
    {
        if (groupIndex >= _byIndex.Count || _byIndex[groupIndex] is null) Refresh();
        return groupIndex < _byIndex.Count ? _byIndex[groupIndex] : null;
    }

    /// <summary>Phase 1: <c>close_all()</c>.</summary>
    public void CloseAll(ClosedSteps into)
    {
        var columns = _stepper.Call(RLContract.Stepper.CloseAll).AsGodotArray();
        int[] agents = columns[(int)CloseSlot.Agents].AsInt32Array();
        float[] rewards = columns[(int)CloseSlot.Rewards].AsFloat32Array();
        int[] outcomes = columns[(int)CloseSlot.Outcomes].AsInt32Array();
        for (int i = 0; i < agents.Length; i++)
        {
            into.Agents.Add(agents[i]);
            into.Rewards.Add(rewards[i]);
            into.Outcomes.Add((StepOutcome)outcomes[i]);
        }
        into.FinalObservations.AddRange(columns[(int)CloseSlot.FinalObservations].AsFloat32Array());
        long[] teams = columns[(int)CloseSlot.PaidTeams].AsInt64Array();
        float[] amounts = columns[(int)CloseSlot.PaidAmounts].AsFloat32Array();
        for (int i = 0; i < teams.Length; i++) into.TeamRewards.Add((teams[i], amounts[i]));
        foreach (var episode in columns[(int)CloseSlot.Episodes].AsGodotArray()) AddEpisode(episode.AsGodotArray(), into);
    }

    /// <summary>Phase 2a: <c>begin_all()</c> (reset, param draw, <c>_on_episode_begin</c>, observe).</summary>
    public void BeginAll(DecisionRequests into)
    {
        var columns = _stepper.Call(RLContract.Stepper.BeginAll).AsGodotArray();
        into.Agents.AddRange(columns[(int)DecisionSlot.Agents].AsInt32Array());
        into.Observations.AddRange(columns[(int)DecisionSlot.Observations].AsFloat32Array());
        into.Masks.AddRange(columns[(int)DecisionSlot.Masks].AsByteArray());
        into.Teams.AddRange(columns[(int)DecisionSlot.Teams].AsInt64Array());
        into.OverTeams.AddRange(columns[(int)DecisionSlot.OverTeams].AsInt64Array());
        ReadMatches(columns[(int)DecisionSlot.Matches].AsInt64Array(), into);
    }

    static void ReadMatches(long[] values, DecisionRequests into)
    {
        for (int at = 0; at < values.Length;)
        {
            var match = new MatchStart(values[at + (int)MatchSlot.Environment], values[at + (int)MatchSlot.Decided] != 0, into.Places.Count,
                (int)values[at + (int)MatchSlot.Sides], into.Members.Count, (int)values[at + (int)MatchSlot.Members]);
            at += (int)MatchSlot.Count;
            into.Matches.Add(match);
            for (int side = 0; side < match.Sides; side++, at += 2) into.Places.Add(new SidePlace(values[at], (int)values[at + 1]));
            for (int member = 0; member < match.Members; member++, at += 3) into.Members.Add(new SideMember(values[at], values[at + 1], values[at + 2] != 0));
        }
    }

    /// <summary>
    /// Phase 2b: <c>apply_actions(values, count)</c>, actions concatenated in <c>DecisionSlot.Agents</c> order. The
    /// array is reused and only grows; <c>count</c> says how much of it is this tick's.
    /// </summary>
    public void ApplyActions(ReadOnlySpan<float> actions)
    {
        if (_actions.Length < actions.Length) _actions = new float[Math.Max(actions.Length, _actions.Length * 2)];
        actions.CopyTo(_actions);
        _stepper.Call(RLContract.Stepper.ApplyActions, _actions, actions.Length);
    }

    /// <summary>Phase 2c: <c>end_all()</c>.</summary>
    public void EndAll() => _stepper.Call(RLContract.Stepper.EndAll);

    /// <summary><c>take_records()</c>: declarations first (they give the ids), then the records by metric id.</summary>
    public void TakeRecords(RecordedMetrics into)
    {
        var columns = _stepper.Call(RLContract.Stepper.TakeRecords).AsGodotArray();
        DeclareMetrics(columns);
        int[] agents = columns[(int)RecordSlot.Agents].AsInt32Array();
        int[] ids = columns[(int)RecordSlot.Metrics].AsInt32Array();
        float[] values = columns[(int)RecordSlot.Values].AsFloat32Array();
        int[] versions = columns[(int)RecordSlot.TableVersions].AsInt32Array();
        for (int i = 0; i < agents.Length; i++)
        {
            if ((uint)ids[i] >= (uint)_metricsById.Count || _metricsById[ids[i]] is not { } metric) continue;
            into.Agents.Add(agents[i]);
            into.Metrics.Add(metric);
            into.Values.Add(values[i]);
            into.TableVersions.Add(versions[i]);
        }
    }

    /// <summary>Metrics declared since the last call (rare: once per name per take-over), each taking the next id.</summary>
    void DeclareMetrics(Godot.Collections.Array columns)
    {
        if (columns[(int)RecordSlot.DeclaredMetrics].AsStringArray() is not { Length: > 0 } names) return;
        int[] reduces = columns[(int)RecordSlot.DeclaredReduces].AsInt32Array();
        int[] formats = columns[(int)RecordSlot.DeclaredFormats].AsInt32Array();
        string[] labels = columns[(int)RecordSlot.DeclaredLabels].AsStringArray();
        for (int i = 0; i < names.Length; i++)
            _metricsById.Add(WireKeys.DeclareMetric(names[i], (Reduce)reduces[i], (MetricFormat)formats[i], labels[i]));
    }

    void AddEpisode(Godot.Collections.Array slots, ClosedSteps into)
    {
        _sources.Clear();
        foreach (var (name, total) in slots[(int)EpisodeSlot.Sources].AsGodotDictionary())
            if (WireKeys.RewardSource(name.AsString()) is { } source) _sources.Add(new SourceTotal(source, total.AsSingle()));
        into.AddEpisode(
            slots[(int)EpisodeSlot.Agent].AsInt32(),
            slots[(int)EpisodeSlot.Reward].AsSingle(),
            slots[(int)EpisodeSlot.Length].AsInt32(),
            (EpisodeResult)slots[(int)EpisodeSlot.Result].AsInt32(),
            new StageRef(slots[(int)EpisodeSlot.Stage].AsInt32()),
            TableVersion.FromWire(slots[(int)EpisodeSlot.TableVersion].AsInt32()),
            CollectionsMarshal.AsSpan(_sources));
    }

    /// <summary>
    /// Re-reads the agent list when the GDScript stepper's version changed; keeps the proxy of every slot whose node
    /// stayed and makes a new one for a slot another node took.
    /// </summary>
    void Refresh()
    {
        int version = _stepper.Call(RLContract.Stepper.Version).AsInt32();
        if (version == _version) return;
        _version = version;
        var nodes = _stepper.Call(RLContract.Stepper.Agents).AsGodotArray();
        for (int i = 0; i < nodes.Count; i++)
        {
            var node = nodes[i].AsGodotObject() as Node;
            if (i == _byIndex.Count) _byIndex.Add(null);
            if (node is null) _byIndex[i] = null;
            else if (_byIndex[i]?.Body != node) _byIndex[i] = GdAgentProxy.Of(node, this, i);
        }
        _live.Clear();
        foreach (var agent in _byIndex)
            if (agent is not null) _live.Add(agent);
    }
}
