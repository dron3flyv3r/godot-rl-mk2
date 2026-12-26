using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using GodotRL.Diagnostics;

namespace GodotRL.Tools;

enum ToolCallKind : byte { Look, Open, Prepare, Run, Action }

/// <summary>One step of a session's work, and what the tool gets of it. What it shows counts only while it is the current, uncancelled one.</summary>
sealed class ToolCall(ToolSession session, ToolCallKind kind) : ToolRun
{
    readonly CancellationTokenSource _source = new();
    readonly List<StagedFiles> _files = [];
    Task _cancelling = Task.CompletedTask;
    bool _ended;
    volatile bool _hasShown;

    public ToolCallKind Kind => kind;
    public bool IsCancelled => _source.IsCancellationRequested;
    /// <summary>What the inputs reported when the tool could not be opened, so there is no tool to ask for it.</summary>
    public IReadOnlyList<Diagnostic> OpeningReports { get; set; } = [];
    /// <summary>The tool's <see cref="RLTool.Run"/> was called and came back.</summary>
    public bool IsRunToEnd { get; set; }

    public override CancellationToken Cancellation => _source.Token;

    public override void Show(Result result)
    {
        var shown = ResultTree.Of(result);
        _hasShown = true;
        session.Update(this, state => kind == ToolCallKind.Action ? state with { ActionShown = shown } : state with { Shown = shown, ShownOpening = state.Inputs?.Opening ?? 0 });
    }

    public override void Report(double fraction, string text)
    {
        double shown = double.IsNaN(fraction) ? 0 : Math.Clamp(fraction, 0, 1);
        session.Update(this, state => state with { Fraction = shown, ProgressText = text ?? "" });
    }

    public override ToolFiles Write(OutputFolder folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        if (kind != ToolCallKind.Action)
            throw DiagnosticException.Of(ToolFileCodes.OutsideAction, session.Kind.Id, "Only an action may write files.");
        lock (_files)
        {
            ObjectDisposedException.ThrowIf(_ended, this);
            Cancellation.ThrowIfCancellationRequested();
            var files = StagedFiles.Open(folder.Path, session.ProjectFolder, session.Kind.Id, Cancellation);
            _files.Add(files);
            return files;
        }
    }

    /// <summary>What the author most likely forgot, for a call that ended well; asked before <see cref="End"/>.</summary>
    public IReadOnlyList<Diagnostic> Forgotten()
    {
        var forgotten = new DiagnosticList();
        if (IsRunToEnd && !_hasShown)
            forgotten.Warn(ToolSessionCodes.ShowedNothing, session.Kind.Id, $"{session.Kind.Label} ran to its end but showed nothing.");
        lock (_files)
            foreach (var files in _files.Where(files => !files.IsFinished))
                forgotten.Warn(ToolFileCodes.NotFinished, files.Target, $"Nothing was written to {files.Target}: Finish() was not called.");
        return forgotten.All;
    }

    /// <summary>Returns at once: what the tool registered on the token runs on the thread pool.</summary>
    public void Cancel()
    {
        if (!IsCancelled) _cancelling = _source.CancelAsync();
    }

    /// <summary>Removes files that were not finished, and waits for what the tool registered on the token.</summary>
    public async Task End()
    {
        lock (_files)
        {
            _ended = true;
            // The first folder may have made a parent the later ones are in, so it goes last.
            for (int i = _files.Count - 1; i >= 0; i--) _files[i].Dispose();
            _files.Clear();
        }
        await _cancelling.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    }
}
