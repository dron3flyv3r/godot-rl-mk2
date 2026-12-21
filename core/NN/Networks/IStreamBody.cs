using GodotRL.NN.Graphs;

namespace GodotRL.NN.Networks;

/// <summary>
/// A network script as the tracer drives it, whatever its language: its sharing, and one body (or every head) per
/// stream. The C# side is <see cref="CodeStreamBody"/>; a GDScript network answers through the network contract.
/// </summary>
public interface IStreamBody
{
    Sharing Sharing { get; }
    /// <summary>Records one stream: builds the script, runs <c>forward()</c> (or <c>heads()</c>) on the request's inputs.</summary>
    StreamTrace TraceStream(StreamRequest request);
}
