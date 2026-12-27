using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.Tensors;

namespace GodotRL.Tools.BuiltIn;

/// <summary>All about one filter: its answer, the places it answered most strongly, and the action without it.</summary>
sealed class FilterCard(ExplainedOutput output, Recording recording, LayerRef layer, StepPictures pictures)
{
    /// <param name="places">Null while they are looked for.</param>
    public Card Of(int filter, RecordedStep step, Picture answer, IReadOnlyList<StrongPlace>? places, NetworkPass now, Tensor? memory) =>
        new($"Filter {filter}", new Column([
            Result.Row(new PictureView(pictures.Of(step), "The picture"), new PictureView(answer, "Its answer")),
            .. places is null ? (Result[])[new Text("Looking for the strongest places…")] : StrongestIn(places),
            .. SwitchedOff(filter, step, now, memory),
        ]));

    IEnumerable<Result> StrongestIn(IReadOnlyList<StrongPlace> places)
    {
        yield return new Text(places.Any(place => place.Patch is not null) ? "Strongest in the recording, inside the square" : "Strongest in the recording");
        yield return new PictureStrip([.. places.Select(place => new PictureItem(CutOf(place), $"Ep. {place.Step.Episode.Number}") { Value = place.Answer })]);
        if (places.Any(place => place.Answer < 0)) yield return new Text("An answer below 0 is as strong as one above it.");
    }

    /// <summary>The patch with as much around it on every side, so what the filter saw can be recognised.</summary>
    Picture CutOf(StrongPlace place)
    {
        var picture = PictureOf(place.Step);
        return place.Patch is { } patch ? picture.Outlined(patch).Cut(patch.Grown(Math.Max(patch.Height, patch.Width))) : picture;
    }

    Picture PictureOf(RecordedStep step) => new StepPictures(recording, pictures.Input).Of(step);

    /// <summary>What the model does at the step now, and what it would do with the filter switched off.</summary>
    IEnumerable<Result> SwitchedOff(int filter, RecordedStep step, NetworkPass now, Tensor? memory)
    {
        var mask = recording.Masks([step]);
        var without = output.Model.Without(layer, filter).Pass(recording.Rows([step]), memory);
        yield return new Text($"Switched off at this step: {output.Action.Label}");
        yield return ActionResult.Of(output, ActionAnswer.Of("now", output, now.Parameters, mask), ActionAnswer.Of("without it", output, without.Parameters, mask, TextTone.Warning));
        if (output.IsChoice && output.Allowed(mask).Count(allowed => allowed) == 1) yield return new Text(StepAction.OnlyChoice);
    }
}
