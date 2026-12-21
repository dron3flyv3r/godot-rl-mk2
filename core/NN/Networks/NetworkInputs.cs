using GodotRL.Observations;
using GodotRL.NN.Tracing;

namespace GodotRL.NN.Networks;

/// <summary>What a network's <c>forward()</c> reads in one stream: the packed vector, each tensor observation, and the action in a stream whose head reads it (a Q critic).</summary>
public sealed class NetworkInputs
{
    internal NetworkInputs() { }

    /// <summary>The packed vector of every value observation.</summary>
    public Symbol Vector => throw TraceRecorder.NotBuilt();
    /// <summary>A tensor observation (its own input, such as an image).</summary>
    public Symbol this[ObservationKey key] => throw TraceRecorder.NotBuilt();
    public bool HasAction => throw TraceRecorder.NotBuilt();
    /// <summary>The action; <c>network.no_action</c> in a stream without one.</summary>
    public Symbol Action => throw TraceRecorder.NotBuilt();
}
