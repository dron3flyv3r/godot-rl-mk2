using System;
using System.Collections.Generic;
using System.Linq;

namespace GodotRL.Tools.BuiltIn;

/// <summary>Explains many steps, and shows what is there while it does.</summary>
sealed class ExplainingWork(ToolRun run, Func<Result> page)
{
    static readonly TimeSpan BetweenPages = TimeSpan.FromSeconds(1);

    /// <summary>Null until something had to be worked out.</summary>
    long? _shownAt;

    /// <summary>Only what is not known yet, so nothing is shown twice when all is.</summary>
    public void Do(string what, IReadOnlyList<RecordedStep> steps, IReadOnlyList<IExplainedPart> parts)
    {
        var missing = steps.Where(step => !parts.All(part => part.Knows(step))).ToArray();
        for (int i = 0; i < missing.Length; i++)
        {
            run.Cancellation.ThrowIfCancellationRequested();
            if (_shownAt is not { } shown || TimeProvider.System.GetElapsedTime(shown) > BetweenPages) Show();
            run.Report((double)i / missing.Length, $"{what}, step {i + 1:N0} of {missing.Length:N0}");
            foreach (var part in parts) part.Explain(missing[i], run.Cancellation);
        }
    }

    void Show()
    {
        run.Show(page());
        _shownAt = TimeProvider.System.GetTimestamp();
    }
}
