using System;

namespace GodotRL.Tools;

/// <summary>A rectangle of a picture in its pixels, counted from the top left. It may reach over the picture's edge.</summary>
public readonly record struct PicturePatch(int Top, int Left, int Height, int Width)
{
    /// <summary>The patch with <paramref name="pixels"/> more on every side.</summary>
    public PicturePatch Grown(int pixels) => new(Top - pixels, Left - pixels, Height + 2 * pixels, Width + 2 * pixels);

    /// <summary>The part inside a picture of this size; null when nothing of it is.</summary>
    internal PicturePatch? ClippedTo(int height, int width)
    {
        int top = Math.Max(Top, 0), left = Math.Max(Left, 0);
        int bottom = Math.Min(Top + Height, height), right = Math.Min(Left + Width, width);
        return bottom > top && right > left ? new(top, left, bottom - top, right - left) : null;
    }

    /// <summary>Moved inside a picture of this size, and made smaller only when it is larger than the picture.</summary>
    internal PicturePatch MovedInto(int height, int width)
    {
        int tall = Math.Clamp(Height, 1, height), wide = Math.Clamp(Width, 1, width);
        return new(Math.Clamp(Top, 0, height - tall), Math.Clamp(Left, 0, width - wide), tall, wide);
    }
}
