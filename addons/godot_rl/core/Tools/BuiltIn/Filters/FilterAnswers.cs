using System;
using System.Collections.Generic;
using System.Linq;

namespace GodotRL.Tools.BuiltIn;

/// <summary>What each filter of a layer gave at one step, as pictures in one scale.</summary>
sealed class FilterAnswers
{
    readonly Picture[] _pictures;

    FilterAnswers(Picture[] pictures) => _pictures = pictures;

    public Picture this[int filter] => _pictures[filter];
    public int Count => _pictures.Length;

    public static FilterAnswers Of(NetworkPass pass, LayerRef layer)
    {
        var answers = pass.Of(layer);
        int height = answers.SizeOf(1), width = answers.SizeOf(2), filters = answers.SizeOf(3);
        float[] values = answers.ToArray();
        float far = values.Where(float.IsFinite).Select(MathF.Abs).DefaultIfEmpty().Max();
        return new FilterAnswers([.. Enumerable.Range(0, filters).Select(filter =>
            Picture.Values(height, width, [.. Enumerable.Range(0, height * width).Select(cell => values[cell * filters + filter])]) with
            {
                Scale = ColorScale.Diverging,
                Range = (-far, far),
            })]);
    }
}
