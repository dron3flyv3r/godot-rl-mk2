namespace GodotRL.Tools;

/// <summary>One picture of a <see cref="PictureStrip"/>.</summary>
public sealed record PictureItem(Picture Picture, string Label = "")
{
    /// <summary>A number beside the label.</summary>
    public float? Value { get; init; }
}
