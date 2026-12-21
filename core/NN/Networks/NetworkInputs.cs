using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.Diagnostics;
using GodotRL.NN.Graphs;
using GodotRL.NN.Tracing;
using GodotRL.Observations;

namespace GodotRL.NN.Networks;

/// <summary>
/// What a network's <c>forward()</c> reads in one stream: the packed vector, each tensor observation, and the action in a
/// stream whose head reads it (a Q critic). Every observation is a graph input, read or not; the action is one when a
/// stream reads it.
/// </summary>
public sealed class NetworkInputs
{
    readonly TraceRecorder _recorder;
    readonly StreamRequest _request;

    internal NetworkInputs(TraceRecorder recorder, StreamRequest request)
    {
        _recorder = recorder;
        _request = request;
    }

    /// <summary>The packed vector of every value observation.</summary>
    public Symbol Vector => Read(ObservationKey.Vector);
    /// <summary>
    /// A tensor observation (its own input, such as an image), by its key: the agent's own, or a sensor's (written under
    /// the sensor's name, <c>radar_sensor/radar</c>), when one sensor writes it.
    /// </summary>
    public Symbol this[ObservationKey key] => Read(WrittenAs(key ?? throw new ArgumentNullException(nameof(key))));
    public bool HasAction => _request.HasAction;
    /// <summary>The action; <c>network.no_action</c> in a stream without one.</summary>
    public Symbol Action => HasAction ? Read(ObservationKey.Action)
        : throw DiagnosticException.Of(TraceCodes.NoAction, _request.Stream,
            $"forward() read the action in the stream '{_request.Stream}', which has none; check HasAction first.");

    /// <summary>Every observation input (the vector first, then each tensor in name order), each read; the action is not one.</summary>
    public IReadOnlyList<Symbol> Observations() =>
        _request.Inputs.Where(input => input.Name != ObservationKey.Action.Name).Select(_recorder.Input).ToArray();

    /// <summary>The input a key names: the one of that name, else the one input written under a sensor's name.</summary>
    string WrittenAs(ObservationKey key)
    {
        var written = _request.Inputs.Select(input => input.Name)
            .Where(name => name == key.Name || name.EndsWith("/" + key.Name, StringComparison.Ordinal)).ToArray();
        if (written.Length <= 1 || written.Contains(key.Name)) return written.Length == 1 ? written[0] : key.Name;
        throw DiagnosticException.Of(NetworkGraph.BadNode, "inputs." + key.Name,
            $"Several sensors write the tensor '{key.Name}' ({string.Join(", ", written)}): read them with Observations(), or name their keys apart.");
    }

    Symbol Read(ObservationKey key) => Read(key.Name);

    Symbol Read(string name)
    {
        foreach (var input in _request.Inputs)
            if (input.Name == name) return _recorder.Input(input);
        throw DiagnosticException.Of(NetworkGraph.BadNode, "inputs." + name,
            $"forward() read the input '{name}', which this behavior does not observe.");
    }
}
