using System;
using System.Collections.Generic;

namespace GodotRL.Tools;

/// <summary>
/// A picture for <see cref="PictureView"/> and <see cref="PictureStrip"/>: colours, or numbers the editor draws in a <see cref="ColorScale"/> of its
/// theme. Everything is row by row from the top left. Immutable: each method gives another picture.
/// </summary>
public sealed record Picture
{
    const int Gray = 1, RedGreenBlue = 3, WithAlpha = 4;

    readonly byte[] _pixels;
    readonly float[] _numbers;

    Picture(int height, int width, byte[] pixels, float[] numbers) => (Height, Width, _pixels, _numbers) = (height, width, pixels, numbers);

    public int Height { get; }
    public int Width { get; }
    /// <summary>1 (grey), 3 (red, green, blue) or 4 (with alpha); 0 for a picture of numbers.</summary>
    public int Channels => _pixels.Length / (Height * Width);
    /// <summary>The colours, channel after channel for each pixel; empty for a picture of numbers.</summary>
    public IReadOnlyList<byte> Pixels => _pixels;
    /// <summary>The numbers of <see cref="Values"/>, one a pixel; empty for a picture of colours.</summary>
    public IReadOnlyList<float> Numbers => _numbers;
    /// <summary>How numbers become colours.</summary>
    public ColorScale Scale { get; init; } = ColorScale.Sequential;
    /// <summary>The numbers with the first and the last colour. Null for the lowest and the highest in the picture, or in all pictures of its strip.</summary>
    public (float Low, float High)? Range { get; init; }
    /// <summary>What is not shown of the data it was made from; empty when all of it is.</summary>
    public string Note { get; init; } = "";
    /// <summary>The patch with a line around it, or null.</summary>
    public PicturePatch? Outline { get; private init; }

    /// <summary>
    /// A picture of colours from 0 to 1 (as a camera observation holds them), channel after channel for each pixel. How many channels follows from the
    /// length: 1, 3 or 4; of any other number the first is shown in grey.
    /// </summary>
    public static Picture Colors(int height, int width, ReadOnlySpan<float> colors)
    {
        var pixels = new byte[colors.Length];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = ByteOf(colors[i]);
        return OfPixels(height, width, pixels);
    }

    /// <summary>A picture of colours from 0 to 255, else as <see cref="Colors(int, int, ReadOnlySpan{float})"/>.</summary>
    public static Picture Colors(int height, int width, ReadOnlySpan<byte> colors) => OfPixels(height, width, colors.ToArray());

    /// <summary>A picture of numbers, one a pixel. NaN is an empty pixel.</summary>
    public static Picture Values(int height, int width, ReadOnlySpan<float> values)
    {
        CheckSize(height, width);
        if (values.Length != height * width) throw new ArgumentException($"{height} rows of {width} need {height * width} values, not {values.Length}.", nameof(values));
        return new Picture(height, width, [], values.ToArray());
    }

    /// <summary>
    /// This picture of colours as under a spotlight: bright where <paramref name="mask"/> is high, grey and dark where it is low. The mask has a number a
    /// pixel; zero and below is dark. <paramref name="fullAt"/> is the number that is fully lit: without it, the 2% highest are.
    /// </summary>
    public Picture Lit(ReadOnlySpan<float> mask, float? fullAt = null)
    {
        CheckMask(mask);
        if (_pixels.Length == 0) throw new InvalidOperationException("Only a picture of colours can be lit, not one of values.");
        return new Picture(Height, Width, Spotlight.On(_pixels, Channels, PictureMask.Shares(mask, fullAt)), []) { Note = Note, Outline = Outline };
    }

    /// <summary><paramref name="mask"/> alone as a picture of numbers, from 0 to what <see cref="Lit"/> lights fully.</summary>
    public Picture Heat(ReadOnlySpan<float> mask, float? fullAt = null)
    {
        CheckMask(mask);
        return new Picture(Height, Width, [], mask.ToArray()) { Range = (0, PictureMask.FullAt(mask, fullAt)), Note = Note, Outline = Outline };
    }

    /// <summary>This picture with a thin line around <paramref name="patch"/>, or around the part of it that is inside.</summary>
    public Picture Outlined(PicturePatch patch) => this with { Outline = patch.ClippedTo(Height, Width) };

    /// <summary>
    /// The part inside <paramref name="patch"/>, with its outline and in the same colours. A patch that reaches over the edge is moved inside, so
    /// cuts of one size stay of one size.
    /// </summary>
    public Picture Cut(PicturePatch patch)
    {
        var part = patch.MovedInto(Height, Width);
        var cut = new Picture(part.Height, part.Width, CutOf(_pixels, Channels, part), CutOf(_numbers, _numbers.Length > 0 ? 1 : 0, part)) { Note = Note, Scale = Scale };
        return cut with
        {
            Range = _numbers.Length > 0 ? Range ?? PictureRange.Of([this]) : null,
            Outline = Outline is { } line ? new PicturePatch(line.Top - part.Top, line.Left - part.Left, line.Height, line.Width).ClippedTo(part.Height, part.Width) : null,
        };
    }

    static Picture OfPixels(int height, int width, byte[] pixels)
    {
        CheckSize(height, width);
        int size = height * width, channels = pixels.Length / size;
        if (channels == 0 || pixels.Length % size != 0)
            throw new ArgumentException($"{height} rows of {width} pixels need {size} numbers for each channel, not {pixels.Length} in all.", nameof(pixels));
        if (channels is Gray or RedGreenBlue or WithAlpha) return new Picture(height, width, pixels, []);
        var first = new byte[size];
        for (int i = 0; i < size; i++) first[i] = pixels[i * channels];
        return new Picture(height, width, first, []) { Note = $"Only the first of {channels} channels is shown." };
    }

    T[] CutOf<T>(T[] from, int channels, PicturePatch part)
    {
        var cut = new T[part.Height * part.Width * channels];
        int row = part.Width * channels;
        for (int y = 0; y < part.Height; y++) Array.Copy(from, ((part.Top + y) * Width + part.Left) * channels, cut, y * row, row);
        return cut;
    }

    static byte ByteOf(float color) => float.IsNaN(color) ? (byte)0 : (byte)MathF.Round(Math.Clamp(color, 0, 1) * byte.MaxValue);

    static void CheckSize(int height, int width)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
    }

    void CheckMask(ReadOnlySpan<float> mask)
    {
        if (mask.Length != Height * Width) throw new ArgumentException($"A picture of {Height} by {Width} needs a mask of {Height * Width} numbers, not {mask.Length}.", nameof(mask));
    }
}
