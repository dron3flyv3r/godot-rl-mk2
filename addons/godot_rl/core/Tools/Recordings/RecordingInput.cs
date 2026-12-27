using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace GodotRL.Tools;

/// <summary>
/// The recordings beside the runs that a model of the page can be asked about, newest first. A recording is known by its file name, so it
/// serves every run and checkpoint of the behavior.
/// </summary>
public sealed class RecordingInput : ToolInputKind<Recording>
{
    public override string Id => "recording";
    public override string Label => "Recording";

    public override IReadOnlyList<ToolCandidate> Candidates(ToolSubject subject)
    {
        var models = SubjectModels.Of(subject);
        if (models.Count == 0) return [];
        var fitting = RecordingFolder.ListIn(RecordingFolder.Of(subject))
            .Where(file => models.Any(model => RecordingFit.Fits(file.Summary.Header.Observations, file.Summary.Header.Actions, model))).ToArray();
        return [.. fitting.Zip(RecordingLabels.Of(fitting), (file, label) => new ToolCandidate(Path.GetFileName(file.Path), label))];
    }

    public override string NoneReason(ToolSubject subject) =>
        SubjectModels.Of(subject).Count == 0 ? "There is no model yet that a recording could be made with."
        : RecordingFolder.ListIn(RecordingFolder.Of(subject)).Count == 0 ? "Nothing has been recorded yet."
        : "No recording fits this model yet. The agents in the others see or do something else.";

    public override string Stamp(ToolCandidate candidate, ToolSubject subject) => FileStamp.Of(PathOf(candidate, subject));

    public override Recording Load(ToolCandidate candidate, ToolLoadContext context) =>
        Recording.Load(PathOf(candidate, context.Subject), context.Diagnostics, context.Cancellation);

    static string PathOf(ToolCandidate candidate, ToolSubject subject) => Path.Combine(RecordingFolder.Of(subject) ?? "", candidate.Key);
}
