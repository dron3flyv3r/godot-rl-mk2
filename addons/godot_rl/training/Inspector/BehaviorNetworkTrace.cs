using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Godot;
using GodotRL.Actions;
using GodotRL.Algorithms;
using GodotRL.Bridge;
using GodotRL.Config;
using GodotRL.Diagnostics;
using GodotRL.Discovery;
using GodotRL.NN.Graphs;
using GodotRL.NN.Networks;
using GodotRL.Observations;
using GodotRL.Policies;
using TraceKeys = GodotRL.NetworkInspection.TraceKeys;

namespace GodotRL;

/// <summary>
/// A behavior's network as a run would train it, traced in the editor without running the game: the observations and
/// actions the scene's agents declare (<see cref="DeclaredObservations"/>, <see cref="DeclaredActions"/>), the algorithm
/// in force, and the same <see cref="PolicyPlan"/> the trainer builds from. Scripts the editor does not run (a network
/// script that is not <c>@tool</c>, a C# config it loaded as a placeholder) run through <see cref="RunnableScripts"/>. The answer is the <see cref="TraceKeys"/> form the viewer reads.
/// </summary>
internal static class BehaviorNetworkTrace
{
    public static Godot.Collections.Dictionary Of(Node root, Resource behavior, Resource? algorithm)
    {
        var diagnostics = new DiagnosticList();
        using var scene = BehaviorScene.Of(root, behavior);
        var declared = DeclaredObservations.DeclarationForBehavior(scene.Root, behavior, diagnostics);
        var observations = declared?.Spec;
        var actions = observations is null ? null : DeclaredActions.ForBehavior(scene.Root, behavior, diagnostics);
        if (observations is null || actions is null)
            return diagnostics.HasErrors ? Failed(diagnostics) : [];
        if ((algorithm is null ? null : RunnableScripts.Live(algorithm)) is not RLAlgorithmConfig leaf)
        {
            diagnostics.Error(RLContract.DiagnosticCodes.BehaviorNoAlgorithm, behavior.ResourcePath,
                $"Behavior '{new BehaviorRef(behavior).Name}' has no algorithm, so its network is not known; set the Academy's default algorithm, or override the behavior's.");
            return Failed(diagnostics);
        }
        var config = leaf.ToCore(diagnostics);
        var network = new BehaviorRef(behavior).Network;
        var answer = new Godot.Collections.Dictionary { [TraceKeys.Script] = ScriptOf(network), [TraceKeys.Sources] = declared!.Sources };
        var source = diagnostics.HasErrors ? null : SourceOf(network, diagnostics);
        var plan = diagnostics.HasErrors ? null : PolicyPlan.For(config, observations, actions, source, diagnostics);
        if (plan is null) return Failed(diagnostics, answer);
        answer[TraceKeys.Actions] = Json.ParseString(JsonOf(plan.Actions.WriteJson));
        if (network is null && config.Policy is null) answer[TraceKeys.Description] = DescriptionOf(config, plan.Source);
        try
        {
            var traced = Traced(plan);
            answer[TraceKeys.Graph] = JsonOf(w => traced.Graph.WriteJson(w));
            answer[TraceKeys.Hash] = GraphPolicy.Exported(traced.Graph).Hash();
            answer[TraceKeys.Renames] = new Godot.Collections.Array(traced.Renames.Select(r =>
                (Variant)new Godot.Collections.Dictionary { [TraceKeys.From] = r.From, [TraceKeys.To] = r.To }));
            return answer;
        }
        catch (NetworkTraceException e)
        {
            answer[TraceKeys.Error] = ErrorOf(e.Diagnostics, e.ModulePath, e.Location);
            return answer;
        }
        catch (DiagnosticException e)
        {
            return Failed(e.Diagnostics, answer);
        }
    }

    static TracedNetwork Traced(PolicyPlan plan) => plan.Source switch
    {
        TracedPolicySource traced => traced.Trace(plan.Context),
        var source => new TracedNetwork(source.Build(plan.Context).Graph, [], NetworkLanguage.CSharp),
    };

    static PolicySource? SourceOf(Resource? network, DiagnosticList diagnostics)
    {
        if (network is null) return null;
        var live = RunnableScripts.Live(network);
        if (live is null)
        {
            diagnostics.Error(Networks.GdStreamBody.TraceFailed, ScriptOf(network), "The network script does not compile, so it cannot be traced.");
            return null;
        }
        return Networks.BehaviorNetwork.SourceOf(live, diagnostics);
    }

    static string DescriptionOf(AlgorithmConfig config, PolicySource source)
    {
        string algorithm = AlgorithmKind.For(config).Label;
        return source is NetworkPolicySource { Network: Network network }
            ? $"{algorithm}'s default network: {network.Summary}, {SharingText.Of(network.Sharing)}."
            : $"{algorithm}'s default network.";
    }

    static string ScriptOf(Resource? network) =>
        network?.GetScript().AsGodotObject() is Script script ? script.ResourcePath : network?.ResourcePath ?? "";

    static Godot.Collections.Dictionary Failed(DiagnosticList diagnostics, Godot.Collections.Dictionary? answer = null)
    {
        answer ??= [];
        answer[TraceKeys.Error] = ErrorOf(diagnostics, null, null);
        return answer;
    }

    static Godot.Collections.Dictionary ErrorOf(DiagnosticList diagnostics, string? modulePath, SourceLocation? source)
    {
        var first = diagnostics.All.First(d => d.Severity == Severity.Error);
        var error = new Godot.Collections.Dictionary
        {
            [TraceKeys.Code] = first.Code.Name,
            [TraceKeys.Message] = first.Message,
            [TraceKeys.Path] = modulePath ?? first.Path,
        };
        if (source is not null)
        {
            error[TraceKeys.File] = source.File;
            error[TraceKeys.Line] = source.Line;
        }
        return error;
    }

    static string JsonOf(System.Action<Utf8JsonWriter> write)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream)) write(writer);
        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
