using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace GodotRL.Tools;

/// <summary>One of the tool's recordings, by the model that played in it; the oldest first.</summary>
public sealed class RecordingOptionKind : ChoiceOptionKind<Recording>
{
    public override string Id => "recording";
    public override string Label => "Recording";

    protected override IEnumerable<Recording> Choices(ToolOptionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return InOrder(context.Inputs.OfType<Recording>());
    }

    protected override string KeyOf(Recording value) => Path.GetFileName(value.Path);
    protected override string LabelOf(Recording value) => LabelsOf([value])[0];
    protected override IReadOnlyList<string> LabelsOf(IReadOnlyList<Recording> choices) => NamesOf(choices);

    /// <summary>By age, so each keeps its place and its colour when a newer one is added.</summary>
    internal static IReadOnlyList<Recording> InOrder(IEnumerable<Recording> recordings) =>
        [.. recordings.OrderBy(recording => recording.Created).ThenBy(recording => recording.Path, StringComparer.Ordinal)];

    /// <summary>The models that played, with the time of the recording where two are called the same, and its file for a copy.</summary>
    internal static IReadOnlyList<string> NamesOf(IReadOnlyList<Recording> recordings)
    {
        var names = RecordingLabels.Apart(PlayedModelNames.Of([.. recordings.Select(recording => recording.Source)]), [.. recordings.Select(recording => recording.Created)]);
        return [.. names.Select((name, i) => names.Count(other => other == name) == 1 ? name : $"{name} · {Path.GetFileName(recordings[i].Path)}")];
    }
}
