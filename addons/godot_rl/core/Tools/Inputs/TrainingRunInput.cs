using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GodotRL.Training.Session;

namespace GodotRL.Tools;

/// <summary>The page's run, or the shown runs.</summary>
public sealed class TrainingRunInput : ToolInputKind<TrainingRun>
{
    public override string Id => "training_run";
    public override string Label => "Run";

    public override IReadOnlyList<ToolCandidate> Candidates(ToolSubject subject)
    {
        var runs = SubjectRuns.Of(subject);
        return runs.Zip(RunLabels.Of(runs), (folder, label) => new ToolCandidate(folder, label)).ToArray();
    }

    public override string NoneReason(ToolSubject subject) =>
        subject.RunFolder is not null ? "This run has not written anything yet."
        : subject.ModelPath is not null ? "The run that trained this model is not beside it. Open the tool from the run."
        : "No run is shown.";

    /// <summary>The files, and whether run.json was written lately: a game that dies changes no file, yet its run is no longer live.</summary>
    public override string Stamp(ToolCandidate candidate, ToolSubject subject)
    {
        string status = Path.Combine(candidate.Key, RunFolder.RunJson);
        bool fresh = RunLiveness.IsFresh(File.GetLastWriteTimeUtc(status), DateTime.UtcNow);
        return $"{FileStamp.Of(status)}|{FileStamp.Of(Path.Combine(candidate.Key, RunFolder.Metrics))}|{(fresh ? "fresh" : "silent")}";
    }

    public override TrainingRun Load(ToolCandidate candidate, ToolLoadContext context)
    {
        context.Cancellation.ThrowIfCancellationRequested();
        return TrainingRun.Load(candidate.Key, context.Diagnostics);
    }
}
