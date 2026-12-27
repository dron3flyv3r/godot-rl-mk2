using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace GodotRL.Tools.BuiltIn;

/// <summary>What one picture input did for the action: at the chosen step, and step by step.</summary>
sealed class PicturePart(StepPictures pictures, ExplainedSteps explained, PictureLook look) : IExplainedPart
{
    public bool Knows(RecordedStep step) => explained.Known(step) is not null;

    public void Explain(RecordedStep step, CancellationToken cancellation) => explained.At(step, cancellation);

    public IEnumerable<Result> Beside(RecordedStep step)
    {
        yield return new PictureView(pictures.Of(step), $"What the agent saw{NameOf(", ")}");
        yield return new PictureView(Mattered(step), $"What mattered{NameOf(", ")}");
    }

    /// <summary>The steps to click; the number is the brightest spot's.</summary>
    public IEnumerable<PictureItem> Strip(RecordedEpisode episode) =>
        episode.Steps.Select(step => new PictureItem(Mattered(step), StepPictures.LabelOf(step)) { Value = Mask(step) is { } mask ? mask.Max() : null });

    /// <summary>What was seen, until the step is explained.</summary>
    Picture Mattered(RecordedStep step) => Mask(step) is not { } mask ? pictures.Of(step) : look == PictureLook.Spotlight ? pictures.Of(step).Lit(mask) : pictures.Of(step).Heat(mask);

    /// <summary>How much each pixel mattered, for or against, all its channels together.</summary>
    float[]? Mask(RecordedStep step)
    {
        if (explained.Known(step)?.Values is not { } values) return null;
        var picture = pictures.Of(step);
        int channels = values.Length / (picture.Height * picture.Width);
        return [.. values.Chunk(channels).Select(pixel => MathF.Abs(pixel.Sum()))];
    }

    /// <summary>Only an agent with several pictures needs to be told which one it is.</summary>
    string NameOf(string before) => IsOnly ? "" : before + pictures.Input.Name;

    public bool IsOnly { get; init; } = true;
}
