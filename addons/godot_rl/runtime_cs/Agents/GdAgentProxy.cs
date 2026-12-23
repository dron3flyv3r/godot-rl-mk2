using Godot;
using GodotRL.Actions;
using GodotRL.Diagnostics;
using GodotRL.Observations;

namespace GodotRL.Bridge;

/// <summary>
/// A GDScript agent: identity and specs, read once at registration through <c>_rl_core()</c> and the
/// contract's <c>Core</c> names. Its group is the <see cref="GdStepperProxy"/>; its group index is its index in
/// the GDScript stepper.
/// </summary>
internal sealed class GdAgentProxy : IAgent
{
    ObservationSpec? _observation;
    DeclaredObservation? _declared;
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
    public ObservationSpec Observation => _observation ??= ObservationSpecDictionary.Read(Core.Call(RLContract.Core.ObservationSpec).AsGodotDictionary());
    /// <summary>From the GDScript <c>RLObservationDeclaration.of_agent()</c>: the agent's sensors' declarations and its static keys.</summary>
    public DeclaredObservation Declared => _declared ??= DeclaredObservation.Of(Body);
    /// <summary>
    /// From <c>action_spec()</c>, under <see cref="ActionBranchKeys"/>; a branch's optional head id resolves here through
    /// <c>Catalog&lt;ActionHeadKind&gt;</c> (the wire boundary), by the model header's reader.
    /// </summary>
    public ActionSpec Actions => _actions ??= ReadActions(Core.Call(RLContract.Core.ActionSpec).AsGodotDictionary());

    public bool DecidesOnRequest => Core.Call(RLContract.Core.DecidesOnRequest).AsBool();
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

    public void PlayHeuristic(bool plays)
    {
        if (GodotObject.IsInstanceValid(Core)) Core.Call(RLContract.Core.SetHeuristicOverride, plays);
    }

    public void Interrupt()
    {
        if (GodotObject.IsInstanceValid(Core)) Core.Call(RLContract.Core.Interrupt);
    }

    /// <summary>The proxy for a node with <c>_rl_core()</c>; null when it has none.</summary>
    public static GdAgentProxy? Of(Node node, GdStepperProxy group, int groupIndex) =>
        node.HasMethod(RLContract.Agent.Core) ? new GdAgentProxy(node, node.Call(RLContract.Agent.Core).AsGodotObject(), group, groupIndex) : null;

    static ActionSpec ReadActions(Godot.Collections.Dictionary spec)
    {
        var diagnostics = new DiagnosticList();
        var actions = ActionSpecDictionary.Read(spec, diagnostics);
        foreach (var diagnostic in diagnostics.All) RLLog.Report(diagnostic);
        return actions;
    }
}
