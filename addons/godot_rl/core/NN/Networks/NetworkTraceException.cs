using GodotRL.Diagnostics;
using GodotRL.NN.Graphs;

namespace GodotRL.NN.Networks;

/// <summary>
/// A network that cannot be traced, with where its first problem is in the script: the module path and the line, so
/// the editor can name the layer and open the script there. The diagnostics are the same as any trace failure's.
/// </summary>
public sealed class NetworkTraceException(DiagnosticList diagnostics, string modulePath, SourceLocation? source) : DiagnosticException(diagnostics)
{
    /// <summary>The module the problem is in (<c>eyes.layers.2</c>); empty when it is the network as a whole.</summary>
    public string ModulePath { get; } = modulePath;
    public SourceLocation? Location { get; } = source;

    public static NetworkTraceException Of(DiagnosticCode code, string path, string message, string modulePath, SourceLocation? source)
    {
        var list = new DiagnosticList();
        list.Error(code, path, message);
        return new NetworkTraceException(list, modulePath, source);
    }
}
