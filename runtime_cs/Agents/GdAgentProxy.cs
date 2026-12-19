using System;
using System.Collections.Generic;
using System.Text.Json;
using Godot;
using GodotRL.Actions;
using GodotRL.Diagnostics;
using GodotRL.Observations;
using GodotRL.Tensors;

namespace GodotRL.Bridge;

/// <summary>
/// A GDScript agent: identity and specs, read once at registration through <c>_rl_core()</c> and the
/// contract's <c>Core</c> names. Its group is the <see cref="GdStepperProxy"/>; its group index is its index in
/// the GDScript stepper.
/// </summary>
internal sealed class GdAgentProxy : IAgent
{
    ObservationSpec? _observation;
    ActionSpec? _actions;

    public GdAgentProxy(Node body, GodotObject core, GdStepperProxy group, int groupIndex)
    {
        Body = body;
        Core = core;
        Group = group;
        GroupIndex = groupIndex;
    }

    public IAgentGroup Group { get; }
    public int GroupIndex { get; }

    public Node Body { get; }
    /// <summary>The object <c>_rl_core()</c> returned (agent_runtime.gd).</summary>
    public GodotObject Core { get; }
    public BehaviorRef? Behavior =>
        Core.Call(RLContract.Core.Behavior).AsGodotObject() is Resource behavior ? new BehaviorRef(behavior) : null;
    /// <summary>From <c>observation_spec()</c>, under <see cref="ObservationSpecKeys"/>.</summary>
    public ObservationSpec Observation => _observation ??= ReadObservation(Core.Call(RLContract.Core.ObservationSpec).AsGodotDictionary());
    /// <summary>
    /// From <c>action_spec()</c>, under <see cref="ActionBranchKeys"/>; a branch's optional head id resolves here through
    /// <c>Catalog&lt;ActionHeadKind&gt;</c> (the wire boundary), by the model header's reader.
    /// </summary>
    public ActionSpec Actions => _actions ??= ReadActions(Core.Call(RLContract.Core.ActionSpec).AsGodotDictionary());

    public int DecisionPeriod => Core.Call(RLContract.Core.DecisionPeriod).AsInt32();
    public bool RepeatActions => Core.Call(RLContract.Core.RepeatActions).AsBool();

    public bool IsExternal
    {
        get => GodotObject.IsInstanceValid(Core) && Core.Call(RLContract.Core.IsExternal).AsBool();
        set
        {
            if (GodotObject.IsInstanceValid(Core)) Core.Call(RLContract.Core.SetExternal, value);
        }
    }

    public void PlayModel(Resource model)
    {
        if (GodotObject.IsInstanceValid(Core)) Core.Call(RLContract.Core.SetModelOverride, model);
    }

    public void Interrupt()
    {
        if (GodotObject.IsInstanceValid(Core)) Core.Call(RLContract.Core.Interrupt);
    }

    /// <summary>The proxy for a node with <c>_rl_core()</c>; null when it has none.</summary>
    public static GdAgentProxy? Of(Node node, GdStepperProxy group, int groupIndex) =>
        node.HasMethod(RLContract.Agent.Core) ? new GdAgentProxy(node, node.Call(RLContract.Agent.Core).AsGodotObject(), group, groupIndex) : null;

    static ObservationSpec ReadObservation(Godot.Collections.Dictionary spec)
    {
        int size = spec[ObservationSpecKeys.Size].AsInt32();
        var tensors = new List<ObservationKey>();
        int tensorSize = 0;
        foreach (var tensor in spec[ObservationSpecKeys.Tensors].AsGodotArray<Godot.Collections.Dictionary>())
        {
            int[] shape = tensor[ObservationSpecKeys.TensorShape].AsInt32Array();
            tensors.Add(ObservationKey.Tensor(tensor[ObservationSpecKeys.TensorName].AsString(), Array.ConvertAll(shape, d => Dim.Fixed(d))));
            tensorSize += Product(shape);
        }
        string[] names = spec[ObservationSpecKeys.Names].AsStringArray();
        int vectorSize = size - tensorSize;
        return new ObservationSpec(vectorSize, names.Length == vectorSize ? names : null, tensors);
    }

    static ActionSpec ReadActions(Godot.Collections.Dictionary spec)
    {
        var diagnostics = new DiagnosticList();
        using var json = JsonDocument.Parse(Json.Stringify(spec[ActionBranchKeys.Branches]));
        var actions = ActionSpec.ReadJson(json.RootElement, diagnostics);
        foreach (var diagnostic in diagnostics.All) RLLog.Report(diagnostic);
        return actions;
    }

    static int Product(int[] shape)
    {
        int product = 1;
        foreach (int d in shape) product *= d;
        return product;
    }
}
