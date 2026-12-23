using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.Actions;
using GodotRL.Keys;
using GodotRL.Models.Renaming;
using GodotRL.NN.Graphs;
using GodotRL.NN.Layers;
using GodotRL.NN.Networks;
using GodotRL.Policies;
using GodotRL.Tensors;

namespace GodotRL.Models.Starting;

/// <summary>What became of each action when a model's weights were applied, by name.</summary>
internal sealed record ActionStarts(List<string> Kept, List<string> Converted, List<string> New, List<string> Exploring, List<string> OtherRanges);

/// <summary>
/// The plan that puts a model's weights into today's policy. Every layer of the network needs its counterpart in the model
/// (the same module path under the script's renames, layer and settings) that reads the same values. Only a linear layer may
/// read other observations than it did: its weights are placed by <see cref="ColumnMap"/>. The plugin's heads are placed action by
/// action, by name; a script's own heads need the same actions. Any network whose first layers join their inputs can so
/// gain observations; one that mixes them in another way first does not match and says so.
/// </summary>
internal sealed class WeightTransfer
{
    readonly ModelFile _model;
    readonly GraphPolicy _policy;
    readonly Dictionary<string, Tensor> _tensors;
    readonly List<(GraphNode Saved, GraphNode Today, ColumnMap? Columns)> _layers = new();
    readonly HashSet<string> _new = new(StringComparer.Ordinal);
    readonly HashSet<string> _dropped = new(StringComparer.Ordinal);
    readonly bool _pluginHeads;
    ColumnMap? _features;
    float[]? _typical;

    WeightTransfer(ModelFile model, GraphPolicy policy)
    {
        _model = model;
        _policy = policy;
        _tensors = policy.Network.NamedTensors().ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
        _pluginHeads = HasPluginHeads(policy.Graph);
    }

    /// <summary>Labels of today's observations the model did not know.</summary>
    public IReadOnlySet<string> NewObservations => _new;
    /// <summary>Labels of the model's observations the agent no longer has.</summary>
    public IReadOnlySet<string> DroppedObservations => _dropped;

    /// <summary>The network's script makes the action parameters itself.</summary>
    public bool OwnHeads => !_pluginHeads;

    /// <summary>The plan, or null and what does not fit.</summary>
    public static WeightTransfer? Plan(ModelFile model, GraphPolicy policy, out string problem)
    {
        var plan = new WeightTransfer(model, policy);
        problem = plan.MatchLayers() ?? plan.MatchActions() ?? "";
        return problem.Length == 0 ? plan : null;
    }

    ActionLayout SavedActions => _model.Header.Actions.Layout;

    /// <summary>Pairs every layer of the body, in graph order; the first difference ends it.</summary>
    string? MatchLayers()
    {
        var saved = _model.Header.Graph;
        var today = _policy.Graph;
        var renamed = new NetworkRenames(today, _policy.Renames, _policy.Language).Apply(saved).Graph;
        var savedLabels = ObservationLabels.Of(_model.Header.Observations);
        var todayLabels = ObservationLabels.Of(_policy.Observations);
        _new.UnionWith(todayLabels.Except(savedLabels, StringComparer.Ordinal));
        _dropped.UnionWith(savedLabels.Except(todayLabels, StringComparer.Ordinal));
        if (_new.Count == todayLabels.Length)
            return _policy.Observations.Names.Count == 0 || _model.Header.Observations.Names.Count == 0
                ? "the observations have no names to match, and their number differs."
                : "it knows none of the agent's observations.";

        var was = FeatureLabels.Of(renamed, savedLabels);
        var now = FeatureLabels.Of(today, todayLabels);
        var left = new Dictionary<string, (GraphNode Renamed, GraphNode Saved)>(StringComparer.Ordinal);
        for (int i = 0; i < renamed.Nodes.Count; i++)
            if (IsLayer(renamed.Nodes[i], was)) left[FeatureLabels.KeyOf(renamed.Nodes[i])] = (renamed.Nodes[i], saved.Nodes[i]);
        foreach (var node in today.Nodes)
        {
            if (!IsLayer(node, now)) continue;
            string key = FeatureLabels.KeyOf(node);
            if (!left.Remove(key, out var pair)) return $"the network has a layer '{key}' that the model lacks.";
            if (!GraphDifference.SameLayer(pair.Renamed, node))
                return $"the layer '{key}' is {Described(node)} now and was {Described(pair.Renamed)}.";
            var (before, after) = (was.Read(pair.Renamed), now.Read(node));
            ColumnMap? columns = null;
            if (!before.AsSpan().SequenceEqual(after))
            {
                columns = ColumnMap.Between(before, after);
                if (node.Settings is not LinearSettings || !OnlyObservations(columns))
                    return $"the layer '{key}' reads other values than it did, and only a linear layer can take new observations.";
            }
            _layers.Add((pair.Saved, node, columns));
        }
        if (left.Count > 0) return $"the model has a layer '{left.Keys.First()}' that the network lacks.";
        if (_pluginHeads != HasPluginHeads(renamed)) return "one of the two networks makes its own heads.";
        return _pluginHeads ? MatchFeatures(renamed, was, now) : MatchOutput(renamed, was, now);
    }

    /// <summary>What the heads read: the last layer's features, or the observations themselves without one.</summary>
    string? MatchFeatures(NetworkGraph saved, FeatureLabels was, FeatureLabels now)
    {
        if (ReadByHeads(saved, was) is not { } before || ReadByHeads(_policy.Graph, now) is not { } after) return "its actions read no features.";
        _features = ColumnMap.Between(before, after);
        return OnlyObservations(_features) ? null : "the actions read other layers than they did.";
    }

    /// <summary>A script's own heads: the same values, in the same order, make the actions.</summary>
    string? MatchOutput(NetworkGraph saved, FeatureLabels was, FeatureLabels now) =>
        was.OutputOf(ActingNode(saved)).SequenceEqual(now.OutputOf(ActingNode(_policy.Graph))) ? null
            : "the network's own heads put the action's values together in another way.";

    static string ActingNode(NetworkGraph graph) => graph.Outputs.Single(o => o.Head == Std.Heads.Policy).Node;

    static string[]? ReadByHeads(NetworkGraph graph, FeatureLabels labels)
    {
        var head = graph.Nodes.FirstOrDefault(n => n.Info is { Part: GraphPart.Head } && n.Settings is LinearSettings);
        return head is null ? null : labels.Read(head);
    }

    string? MatchActions()
    {
        var today = _policy.Actions;
        if (!_pluginHeads)
            return today.Spec.Equals(SavedActions.Spec) ? null : "the network makes its own heads, so its actions must be the same.";
        for (int i = 0; i < today.Spec.Branches.Count; i++)
            if (SavedActionOf(i) is { } saved && CanStart(i, saved)) return null;
        return "it knows none of the agent's actions.";
    }

    /// <summary>Writes the weights; every layer not in the plan (the value estimate, new actions) keeps its fresh ones.</summary>
    public ActionStarts Apply(bool exploreAgain)
    {
        foreach (var (saved, today, columns) in _layers) CopyLayer(saved, today, columns);
        var starts = new ActionStarts([], [], [], [], []);
        if (!_pluginHeads)
        {
            starts.Kept.AddRange(_policy.Actions.Spec.Branches.Select(NameOf));
            return starts;
        }
        for (int i = 0; i < _policy.Actions.Spec.Branches.Count; i++) ApplyAction(i, exploreAgain, starts);
        return starts;
    }

    void ApplyAction(int action, bool exploreAgain, ActionStarts starts)
    {
        string name = NameOf(_policy.Actions.Spec.Branches[action]);
        if (SavedActionOf(action) is not { } saved || !Write(action, weights => Start(action, saved, weights)))
        {
            starts.New.Add(name);
            return;
        }
        var (was, now) = (SavedActions.Spec.Branches[saved].Range, _policy.Actions.Spec.Branches[action].Range);
        if (was != now) starts.OtherRanges.Add(FormattableString.Invariant($"{name} ({was.Low} to {was.High}, now {now.Low} to {now.High})"));
        (IsSameHead(action, saved) ? starts.Kept : starts.Converted).Add(name);
        if (exploreAgain && Write(action, weights => HeadOf(_policy.Actions, action).ExploreAgain(weights))) starts.Exploring.Add(name);
    }

    delegate bool HeadWriter(HeadWeights weights);

    /// <summary>Today's weights of one action, changed in place.</summary>
    bool Write(int action, HeadWriter writer)
    {
        var (weight, bias, learned) = CopiesOf(action);
        if (!writer(new HeadWeights(weight, bias, learned))) return false;
        Store(ComputedOf(action), LinearLayer.Weight.Name, weight);
        Store(ComputedOf(action), LinearLayer.Bias.Name, bias);
        Store(LearnedOf(action), ConstantLayer.Value.Name, learned);
        return true;
    }

    bool Start(int action, int savedAction, HeadWeights to)
    {
        string computed = PluginHeads.ComputedNode(Std.Heads.Policy, SavedActions, savedAction);
        string learned = PluginHeads.LearnedNode(Std.Heads.Policy, SavedActions, savedAction);
        var bias = Saved(computed, LinearLayer.Bias.Name).ToArray();
        var from = new HeadWeights(_features!.Weights(Saved(computed, LinearLayer.Weight.Name), bias.Length), bias, Saved(learned, ConstantLayer.Value.Name).ToArray());
        if (!IsSameHead(action, savedAction)) return HeadOf(_policy.Actions, action).StartFrom(HeadOf(SavedActions, savedAction), from, TypicalOf(savedAction), to);
        from.Weight.CopyTo(to.Weight);
        from.Bias.CopyTo(to.Bias);
        from.Learned.CopyTo(to.Learned);
        return true;
    }

    ReadOnlySpan<float> TypicalOf(int savedAction)
    {
        _typical ??= TypicalParameters.Of(_model);
        var slot = SavedActions.Slots[savedAction];
        return _typical.AsSpan(slot.Params, slot.ParamSize);
    }

    /// <summary>Tried on copies: a plan writes nothing.</summary>
    bool CanStart(int action, int saved)
    {
        var (weight, bias, learned) = CopiesOf(action);
        return Start(action, saved, new HeadWeights(weight, bias, learned));
    }

    (float[] Weight, float[] Bias, float[] Learned) CopiesOf(int action) =>
        (Values(ComputedOf(action), LinearLayer.Weight.Name), Values(ComputedOf(action), LinearLayer.Bias.Name), Values(LearnedOf(action), ConstantLayer.Value.Name));

    string ComputedOf(int action) => PluginHeads.ComputedNode(Std.Heads.Policy, _policy.Actions, action);
    string LearnedOf(int action) => PluginHeads.LearnedNode(Std.Heads.Policy, _policy.Actions, action);

    /// <summary>The model's action of the same name, kind, size and choices; unnamed ones match by place.</summary>
    int? SavedActionOf(int action)
    {
        var today = _policy.Actions.Spec.Branches[action];
        var saved = SavedActions.Spec.Branches;
        for (int i = 0; i < saved.Count; i++)
            if (saved[i].Name == today.Name && (today.Name is not null || i == action))
                return saved[i].Kind == today.Kind && saved[i].Size == today.Size && SameChoices(saved[i], today) ? i : null;
        return null;
    }

    static bool SameChoices(ActionBranch saved, ActionBranch today) =>
        saved.Labels is null || today.Labels is null || saved.Labels.SequenceEqual(today.Labels, StringComparer.Ordinal);

    bool IsSameHead(int action, int saved) => HeadOf(_policy.Actions, action).Id == HeadOf(SavedActions, saved).Id;

    static ActionHeadKind HeadOf(ActionLayout actions, int action) => actions.Slots[action].Head;

    static string NameOf(ActionBranch branch) => branch.Name ?? "(unnamed)";

    void CopyLayer(GraphNode saved, GraphNode today, ColumnMap? columns)
    {
        foreach (var (path, block) in _model.Header.Blocks)
        {
            if (!path.StartsWith(saved.Id + ".", StringComparison.Ordinal)) continue;
            string parameter = path[(saved.Id.Length + 1)..];
            var values = _model.Block(block.Offset, block.Count).Span;
            bool moved = columns is not null && parameter == LinearLayer.Weight.Name;
            Store(today.Id, parameter, moved ? columns!.Weights(values, ((LinearSettings)today.Settings).Units) : values);
        }
    }

    ReadOnlySpan<float> Saved(string node, string parameter) =>
        _model.Header.Blocks.TryGetValue(node + "." + parameter, out var block) ? _model.Block(block.Offset, block.Count).Span : [];

    float[] Values(string node, string parameter) => _tensors.TryGetValue(node + "." + parameter, out var tensor) ? tensor.ToArray() : [];

    void Store(string node, string parameter, ReadOnlySpan<float> values)
    {
        if (_tensors.TryGetValue(node + "." + parameter, out var tensor)) tensor.Write(values);
    }

    /// <summary>A layer that needs its counterpart: not one that only moves values, scales the observation or is the plugin's head.</summary>
    static bool IsLayer(GraphNode node, FeatureLabels labels) =>
        node.Info is not { Part: GraphPart.Preprocessing or GraphPart.Head } && !labels.OnlyMoves(node);

    static bool HasPluginHeads(NetworkGraph graph) => graph.Nodes.Any(n => n.Info is { Part: GraphPart.Head });

    static bool OnlyObservations(ColumnMap columns) => columns.New.Concat(columns.Dropped).All(IsObservation);

    static bool IsObservation(string label) => label.StartsWith(ObservationLabels.Prefix, StringComparison.Ordinal);

    static string Described(GraphNode node) => $"{node.Layer.Label} ({node.Layer.Summary(node.Settings)})";
}
