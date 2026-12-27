using System.Collections.Generic;
using System.Linq;
using GodotRL.Discovery;

namespace GodotRL.Tools;

/// <summary>A <see cref="Picture"/> as plain data: its pixels are one byte array, its numbers one float array.</summary>
static class PictureForm
{
    [GdMirror("res://addons/godot_rl/editor/tools/results/picture_data.gd", Member = "RLKeys")]
    public static class Keys
    {
        public const string Height = "height", Width = "width";
        /// <summary>Of a picture of colours: every channel of every pixel.</summary>
        public const string Pixels = "pixels";
        /// <summary>Of a picture of numbers, with the scale and the numbers its first and last colour stand for.</summary>
        public const string Values = "values", Scale = "scale", Low = "low", High = "high";
        /// <summary>Only when true: it has numbers below the first colour's, or above the last one's.</summary>
        public const string HasLess = "has_less", HasMore = "has_more";
        /// <summary>Only when it has them. The outline is top, left, height and width.</summary>
        public const string Outline = "outline", Note = "note";
    }

    /// <param name="range">For a picture of numbers without a range of its own.</param>
    public static Dictionary<string, object> Of(Picture picture, (float Low, float High) range)
    {
        var form = new Dictionary<string, object> { [Keys.Height] = (long)picture.Height, [Keys.Width] = (long)picture.Width };
        if (picture.Numbers.Count == 0) form[Keys.Pixels] = picture.Pixels;
        else
        {
            var (low, high) = picture.Range ?? range;
            form[Keys.Values] = picture.Numbers;
            form[Keys.Scale] = (long)picture.Scale;
            form[Keys.Low] = (double)low;
            form[Keys.High] = (double)high;
            if (picture.Numbers.Any(number => number < low)) form[Keys.HasLess] = true;
            if (picture.Numbers.Any(number => number > high)) form[Keys.HasMore] = true;
        }
        if (picture.Outline is { } line) form[Keys.Outline] = new List<object>(new[] { line.Top, line.Left, line.Height, line.Width }.Select(side => (object)(long)side));
        if (picture.Note.Length > 0) form[Keys.Note] = picture.Note;
        return form;
    }

    public static Dictionary<string, object> Of(Picture picture) => Of(picture, picture.Range ?? PictureRange.Of([picture]));
}
