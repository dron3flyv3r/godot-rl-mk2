using System.Threading;

namespace GodotRL.Tools.BuiltIn;

/// <summary>A part of the page that needs steps explained before it is whole.</summary>
interface IExplainedPart
{
    bool Knows(RecordedStep step);
    void Explain(RecordedStep step, CancellationToken cancellation);
}
