using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using GodotRL.Observations;

namespace GodotRL.Data;

/// <summary>
/// How one row of a float column is stored when parts of it are images: those values as bytes
/// (<see cref="ImageBytes"/>), the others as the floats they are, in the row's order.
/// </summary>
internal sealed class RowPacking
{
    /// <summary>A run of values stored one way: <paramref name="Value"/> is its place among the values, <paramref name="At"/> among the bytes.</summary>
    readonly record struct Run(int Value, int At, int Count, bool IsImage)
    {
        public int ByteCount => IsImage ? Count : Count * sizeof(float);
    }

    readonly Run[] _runs;

    RowPacking(IReadOnlyList<ValueRange> images, int width)
    {
        var runs = new List<Run>();
        int value = 0, at = 0;
        foreach (var image in images)
        {
            Add(image.Start - value, isImage: false);
            Add(image.Count, isImage: true);
        }
        Add(width - value, isImage: false);
        _runs = runs.ToArray();
        Width = width;
        RowBytes = at;
        Layout = string.Join(',', images.Select(i => FormattableString.Invariant($"{i.Start}+{i.Count}")));

        void Add(int count, bool isImage)
        {
            if (count == 0) return;
            var run = new Run(value, at, count, isImage);
            runs.Add(run);
            value += count;
            at += run.ByteCount;
        }
    }

    /// <summary>For rows of <paramref name="copies"/> flat observations after each other; null when it has no image.</summary>
    public static RowPacking? Of(ObservationSpec observation, int copies = 1)
    {
        if (observation.ImageRanges.Count == 0) return null;
        var images = new List<ValueRange>();
        for (int copy = 0; copy < copies; copy++)
            foreach (var image in observation.ImageRanges)
                images.Add(image with { Start = copy * observation.TotalSize + image.Start });
        return new RowPacking(images, copies * observation.TotalSize);
    }

    /// <summary>The packing <see cref="Layout"/> describes; null when the text describes none for this width.</summary>
    public static RowPacking? Parse(string layout, int width)
    {
        var images = new List<ValueRange>();
        int end = 0;
        foreach (var part in layout.Split(','))
        {
            var numbers = part.Split('+');
            if (numbers.Length != 2 || !TryCount(numbers[0], out int start) || !TryCount(numbers[1], out int count)
                || start < end || count < 1 || count > width - start) return null;
            images.Add(new ValueRange(start, count));
            end = start + count;
        }
        return new RowPacking(images, width);

        static bool TryCount(string text, out int count) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out count);
    }

    /// <summary>Values in a row.</summary>
    public int Width { get; }
    public int RowBytes { get; }
    /// <summary>The image ranges as <c>start+count</c>, comma separated.</summary>
    public string Layout { get; }

    /// <summary>
    /// Writes <paramref name="values"/> over the row's values from <paramref name="first"/> on; false when an image value is
    /// not from 0 to 1.
    /// </summary>
    public bool TryPack(ReadOnlySpan<float> values, int first, Span<byte> row)
    {
        foreach (var run in _runs)
        {
            if (!Overlap(run, first, values.Length, out int from, out int count)) continue;
            var part = values.Slice(from - first, count);
            if (!run.IsImage) MemoryMarshal.AsBytes(part).CopyTo(row[(run.At + (from - run.Value) * sizeof(float))..]);
            else if (!ImageBytes.TryEncode(part, row[(run.At + from - run.Value)..])) return false;
        }
        return true;
    }

    /// <summary>Reads the row's values from <paramref name="first"/> on, as many as <paramref name="values"/> takes.</summary>
    public void Unpack(ReadOnlySpan<byte> row, int first, Span<float> values)
    {
        foreach (var run in _runs)
        {
            if (!Overlap(run, first, values.Length, out int from, out int count)) continue;
            var part = values.Slice(from - first, count);
            if (run.IsImage) ImageBytes.Decode(row.Slice(run.At + from - run.Value, count), part);
            else row.Slice(run.At + (from - run.Value) * sizeof(float), count * sizeof(float)).CopyTo(MemoryMarshal.AsBytes(part));
        }
    }

    /// <summary>Whether every image value of a whole row is from 0 to 1.</summary>
    public bool HoldsImages(ReadOnlySpan<float> row)
    {
        foreach (var run in _runs)
            if (run.IsImage && !ImageBytes.AreImageValues(row.Slice(run.Value, run.Count))) return false;
        return true;
    }

    /// <summary>The first image value of <paramref name="values"/> (the row's from <paramref name="first"/> on) that is not from 0 to 1.</summary>
    public float FirstBadValue(ReadOnlySpan<float> values, int first)
    {
        foreach (var run in _runs)
        {
            if (!run.IsImage || !Overlap(run, first, values.Length, out int from, out int count)) continue;
            foreach (float value in values.Slice(from - first, count))
                if (!ImageBytes.IsImageValue(value)) return value;
        }
        throw new ArgumentException("Every image value is from 0 to 1.", nameof(values));
    }

    static bool Overlap(in Run run, int first, int length, out int from, out int count)
    {
        from = Math.Max(run.Value, first);
        count = Math.Min(run.Value + run.Count, first + length) - from;
        return count > 0;
    }
}
