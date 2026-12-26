using System;
using System.Threading;

namespace GodotRL.Tools;

/// <summary>One call of a tool: how it shows, reports, stops and writes. Everything else a tool can use is an input.</summary>
public abstract class ToolRun
{
    public abstract CancellationToken Cancellation { get; }

    /// <summary>Shows <paramref name="result"/> in place of what the tool showed before; as often as wanted.</summary>
    public abstract void Show(Result result);

    /// <summary><paramref name="fraction"/> from 0 to 1.</summary>
    public abstract void Report(double fraction, string text);

    /// <summary>
    /// A folder to write into, for actions only. Its files replace the target when <see cref="ToolFiles.Finish"/> is called; disposed
    /// before that, the target stays as it was.
    /// </summary>
    public abstract ToolFiles Write(OutputFolder folder);
}
