using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.Diagnostics;
using GodotRL.Keys;
using GodotRL.NN.Graphs;
using GodotRL.NN.Tracing;

namespace GodotRL.NN.Networks;

/// <summary>
/// A network written in C# (<see cref="INetworkDefinition"/>) as a stream body: per stream it is built afresh, its
/// modules found by reflection on its fields (<see cref="ModuleTree"/>), then <c>Heads</c> or <c>Forward</c> runs on
/// <see cref="Symbol"/>s. An exception the script throws is <c>network.script_error</c> at the script's line that threw it.
/// </summary>
public sealed class CodeStreamBody(INetworkDefinition network) : IStreamBody
{
    bool? _definesHeads;

    public INetworkDefinition Network { get; } = network ?? throw new ArgumentNullException(nameof(network));
    public Sharing Sharing => Network.Sharing;
    /// <summary>The network's <c>Heads</c> overrides its base's (read once, by reflection).</summary>
    public bool DefinesHeads => _definesHeads ??= OverridesHeads(Network.GetType());

    public NetworkLanguage Language => NetworkLanguage.CSharp;

    public StreamTrace TraceStream(StreamRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        try
        {
            return Trace(request);
        }
        catch (Exception e) when (e is not DiagnosticException)
        {
            throw ScriptErrors.Of(e, Network.GetType());
        }
    }

    StreamTrace Trace(StreamRequest request)
    {
        var recorder = new TraceRecorder(request.Stream);
        using var active = recorder.Activate();
        Network.Build();
        var modules = ModuleTree.Walk(Network);
        recorder.Adopt(modules);
        var inputs = new NetworkInputs(recorder, request);
        var heads = Network.Heads(inputs);
        string? features = heads is null ? Returned(recorder, Network.Forward(inputs), "forward()", request.Stream) : null;
        var headNodes = heads?.Heads.ToDictionary(pair => pair.Key, pair => Returned(recorder, pair.Value, $"heads() for '{pair.Key.Name}'", request.Stream));
        return new StreamTrace(recorder.Nodes.ToArray(), recorder.Inputs.Select(i => i.Id).ToArray(), features, headNodes,
                               RenamesOf(modules));
    }

    static string Returned(TraceRecorder recorder, Symbol? value, string what, string stream) =>
        value is null
            ? throw DiagnosticException.Of(NetworkGraph.MissingHead, stream, $"{what} returned null in the stream '{stream}'; return the value a layer gave.")
            : recorder.Own(value).Node;

    static bool OverridesHeads(Type type)
    {
        var map = type.GetInterfaceMap(typeof(INetworkDefinition));
        int index = Array.FindIndex(map.InterfaceMethods, m => m.Name == nameof(INetworkDefinition.Heads));
        var heads = map.TargetMethods[index];
        return heads.GetBaseDefinition().DeclaringType != heads.DeclaringType;
    }

    IReadOnlyList<PathRename> RenamesOf(ModuleTree modules) =>
        Network.Renames().Select(rename => new PathRename(rename.OldPath,
            modules.Paths.GetValueOrDefault(rename.Module) ?? throw DiagnosticException.Of(TraceCodes.NotTraced, "renames." + rename.OldPath,
                $"The rename of '{rename.OldPath}' names a {rename.Module.GetType().Name} that is no field of the network.")))
        .ToArray();
}
