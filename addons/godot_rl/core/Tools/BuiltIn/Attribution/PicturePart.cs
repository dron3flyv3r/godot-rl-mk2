using System.Collections.Generic;
using System.Linq;

namespace GodotRL.Tools.BuiltIn;

/// <summary>What one picture input did for the action: at the chosen step, and step by step.</summary>
sealed class PicturePart(StepPictures pictures, ExplainedPicture explained, PictureLook look, string action) : IExplainedPart
{
    public ExplainedSteps Explained => explained;

    public IEnumerable<Result> Beside(RecordedStep step)
    {
        yield return new PictureView(pictures.Of(step), $"What the agent saw{NameOf(", ")}");
        yield return Result.Column(new PictureView(explained.Mattered(step, look), $"What mattered{NameOf(", ")}"), new Text(CheckedMethod.AboutBrightSpots(explained.Method, action)));
    }

    /// <summary>The steps to click; the number is the brightest spot's.</summary>
    public IEnumerable<PictureItem> Strip(RecordedEpisode episode) =>
        episode.Steps.Select(step => new PictureItem(explained.Mattered(step, look), StepPictures.LabelOf(step)) { Value = explained.Known(step)?.Values.Max() });

    /// <summary>Only an agent with several pictures needs to be told which one it is.</summary>
    string NameOf(string before) => IsOnly ? "" : before + pictures.Input.Name;

    public bool IsOnly { get; init; } = true;
}
