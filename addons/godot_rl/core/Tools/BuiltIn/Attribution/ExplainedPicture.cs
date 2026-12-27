using System;
using System.Collections.Generic;
using System.Linq;

namespace GodotRL.Tools.BuiltIn;

/// <summary>One picture input explained: how much each pixel mattered, for or against, all its channels together.</summary>
sealed class ExplainedPicture(AttributionMethod method, ExplainedOutput output, StepPictures pictures, Recording recording, EpisodeMemory memory, StepStore store)
    : ExplainedSteps(method, output, [pictures.Input], recording, memory, store)
{
    /// <summary>The finished pictures of the last episode and look asked for, so a click does not draw a whole strip again.</summary>
    readonly Dictionary<RecordedStep, (KeptStep Of, Picture Picture)> _drawn = [];
    (RecordedEpisode? Episode, PictureLook Look) _drawnOf;

    public override int ValuesPerStep { get; } = recording.Observations.ShapeOf(pictures.Input).Size / recording.Observations.ShapeOf(pictures.Input)[2];

    protected override float[] Keep(RecordedStep step, IReadOnlyList<float[]> explained) =>
        [.. explained[0].Chunk(explained[0].Length / ValuesPerStep).Select(pixel => MathF.Abs(pixel.Sum()))];

    /// <summary>What mattered in the picture of a step; what was seen, until the step is explained.</summary>
    public Picture Mattered(RecordedStep step, PictureLook look)
    {
        if (Known(step) is not { } kept) return pictures.Of(step);
        if (_drawnOf != (step.Episode, look))
        {
            _drawn.Clear();
            _drawnOf = (step.Episode, look);
        }
        if (_drawn.TryGetValue(step, out var drawn) && drawn.Of == kept) return drawn.Picture;
        var picture = look == PictureLook.Spotlight ? pictures.Of(step).Lit(kept.Values) : pictures.Of(step).Heat(kept.Values);
        _drawn[step] = (kept, picture);
        return picture;
    }
}
