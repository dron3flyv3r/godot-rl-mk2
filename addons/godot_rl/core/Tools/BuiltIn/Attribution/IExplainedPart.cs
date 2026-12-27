using System.Threading;

namespace GodotRL.Tools.BuiltIn;

/// <summary>A part of the page that needs steps explained before it is whole.</summary>
interface IExplainedPart
{
    /// <summary>Where its steps are kept, and what it needs of each.</summary>
    ExplainedSteps Explained { get; }

    bool Knows(RecordedStep step) => Explained.Known(step) is not null;
    void Explain(RecordedStep step, CancellationToken cancellation) => Explained.Explain(step, cancellation);
}
