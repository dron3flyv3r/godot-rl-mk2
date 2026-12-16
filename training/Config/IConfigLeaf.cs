using GodotRL.Diagnostics;

namespace GodotRL;

/// <summary>An Inspector resource that builds a core config (<c>RLPpoConfig</c> builds a <c>PpoConfig</c>).</summary>
public interface IConfigLeaf<out TCore>
{
    TCore ToCore(DiagnosticList diagnostics);
}
