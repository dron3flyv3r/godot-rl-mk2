using System;
using System.Collections.Generic;
using GodotRL.Observations;

namespace GodotRL.Data;

/// <summary>
/// The values of a flat observation that are scaled by running statistics: all but the images, which are on a fixed scale
/// and stay as they are. The statistics hold these values only, in the observation's order.
/// </summary>
internal sealed class ScaledValues
{
    readonly ValueRange[] _ranges;

    public ScaledValues(ObservationSpec observation)
    {
        Width = observation.TotalSize;
        var ranges = new List<ValueRange>();
        int next = 0;
        foreach (var image in observation.ImageRanges)
        {
            if (image.Start > next) ranges.Add(new ValueRange(next, image.Start - next));
            next = image.End;
        }
        if (Width > next) ranges.Add(new ValueRange(next, Width - next));
        _ranges = ranges.ToArray();
        foreach (var range in _ranges) Count += range.Count;
    }

    /// <summary>Values of the whole observation.</summary>
    public int Width { get; }
    /// <summary>Scaled values among them.</summary>
    public int Count { get; }
    /// <summary>The scaled values, in runs.</summary>
    public ReadOnlySpan<ValueRange> Ranges => _ranges;

    /// <summary>The place in the statistics of the observation's value <paramref name="value"/>; null for an image's.</summary>
    public int? PlaceOf(int value)
    {
        int place = 0;
        foreach (var range in _ranges)
        {
            if (value >= range.Start && value < range.End) return place + value - range.Start;
            place += range.Count;
        }
        return null;
    }

    /// <summary>The scaled values of one observation, side by side.</summary>
    public void Gather(ReadOnlySpan<float> observation, Span<float> into)
    {
        int place = 0;
        foreach (var range in _ranges)
        {
            observation.Slice(range.Start, range.Count).CopyTo(into[place..]);
            place += range.Count;
        }
    }
}
