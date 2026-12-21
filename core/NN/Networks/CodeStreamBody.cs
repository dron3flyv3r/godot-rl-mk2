using System;
using GodotRL.NN.Graphs;
using GodotRL.NN.Tracing;

namespace GodotRL.NN.Networks;

/// <summary>A network written in C# (<see cref="INetworkDefinition"/>) as a stream body: modules found by reflection on its fields, then traced on <see cref="Symbol"/>s.</summary>
public sealed class CodeStreamBody(INetworkDefinition network) : IStreamBody
{
    public INetworkDefinition Network { get; } = network ?? throw new ArgumentNullException(nameof(network));
    public Sharing Sharing => Network.Sharing;

    public StreamTrace TraceStream(StreamRequest request) => throw TraceRecorder.NotBuilt();
}
