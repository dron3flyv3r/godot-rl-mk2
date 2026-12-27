using System.Collections.Generic;
using System.IO;
using System.Linq;
using GodotRL.Training.Session;

namespace GodotRL.Tools;

/// <summary>
/// A subject's model, and the models its runs kept. A model of the page's run is known by its file name, so "the latest" stays
/// chosen from run to run; any other by its path.
/// </summary>
public sealed class ModelNetworkInput : ToolInputKind<ModelNetwork>
{
    public override string Id => "model";
    public override string Label => "Model";

    public override IReadOnlyList<ToolCandidate> Candidates(ToolSubject subject)
    {
        var found = new List<ToolCandidate>();
        if (subject.ModelPath is { } model && File.Exists(model)) found.Add(new ToolCandidate(model, Path.GetFileNameWithoutExtension(model)));
        if (subject.RunFolder is { } run) found.AddRange(RunModels.In(run).Select(m => new ToolCandidate(m.FileName, m.Label)));
        var shown = subject.ShownRuns.Where(r => r != subject.RunFolder).ToArray();
        var names = RunLabels.Of(shown);
        for (int i = 0; i < shown.Length; i++)
            found.AddRange(RunModels.In(shown[i]).Select(m => new ToolCandidate(Path.Combine(shown[i], m.FileName), $"{names[i]}: {m.Label}")));
        return found;
    }

    public override string NoneReason(ToolSubject subject) =>
        subject.ModelPath is not null ? "The model file is gone."
        : subject.RunFolder is not null ? "This run has not saved a model yet."
        : "None of the shown runs has saved a model.";

    public override string Stamp(ToolCandidate candidate, ToolSubject subject) => FileStamp.Of(PathOf(candidate, subject));

    public override ModelNetwork Load(ToolCandidate candidate, ToolLoadContext context)
    {
        context.Cancellation.ThrowIfCancellationRequested();
        return ModelNetwork.Load(PathOf(candidate, context.Subject), context.Diagnostics);
    }

    internal static string PathOf(ToolCandidate candidate, ToolSubject subject) => Path.Combine(subject.RunFolder ?? "", candidate.Key);
}
