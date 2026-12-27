using System.Collections.Generic;
using System.IO;
using System.Linq;
using GodotRL.Models;

namespace GodotRL.Tools;

/// <summary>
/// The recordings beside the runs that a model of the page can be asked about, newest first; those whose observations have other
/// names than the model's, so they may be of another behavior, come last. A recording is known by its file name, so it serves every run and checkpoint of the behavior.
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
            .Select(file => (File: file, Names: models.Select(model => NamesOf(file.Summary.Header, model)).Max()))
            .Where(file => file.Names is not null)
            .OrderByDescending(file => file.Names).Select(file => file.File).ToArray();
        return [.. fitting.Zip(RecordingLabels.Of(fitting), (file, label) => new ToolCandidate(Path.GetFileName(file.Path), label))];
    }

    /// <summary>Whether the model names what was recorded as the recording does; null when it cannot be asked about it.</summary>
    static bool? NamesOf(RecordingHeader recording, ModelHeader model) =>
        RecordingFit.Of(recording.Observations, recording.Actions, model) is null ? null : recording.Observations.Equals(model.Observations);

    public override string NoneReason(ToolSubject subject) =>
        SubjectModels.Of(subject).Count == 0 ? "There is no model yet that a recording could be made with."
        : RecordingFolder.ListIn(RecordingFolder.Of(subject)).Count == 0 ? "Nothing has been recorded yet."
        : "No recording fits this model yet. The agents in the others see or do something else.";

    public override string Stamp(ToolCandidate candidate, ToolSubject subject) => FileStamp.Of(PathOf(candidate, subject));

    public override Recording Load(ToolCandidate candidate, ToolLoadContext context) =>
        Recording.Load(PathOf(candidate, context.Subject), context.Diagnostics, context.Cancellation);

    static string PathOf(ToolCandidate candidate, ToolSubject subject) => Path.Combine(RecordingFolder.Of(subject) ?? "", candidate.Key);
}
