using System;

namespace GodotRL.Tools;

/// <summary>The colours of a picture that is lit where it matters: what is not lit stays to be recognised, grey and dark.</summary>
static class Spotlight
{
    const int WithAlpha = 4;
    /// <summary>How bright a pixel in the dark is, as a share of its own brightness.</summary>
    const float Dimmed = 0.28f;
    /// <summary>Above 1, what matters a little stays darker, so the brightest places stand out.</summary>
    const float Contrast = 1.3f;

    public static byte[] On(ReadOnlySpan<byte> pixels, int channels, ReadOnlySpan<float> shares)
    {
        int colors = channels == WithAlpha ? channels - 1 : channels;
        var lit = pixels.ToArray();
        for (int i = 0; i < shares.Length; i++)
        {
            var pixel = lit.AsSpan(i * channels, colors);
            float light = MathF.Pow(shares[i], Contrast), dark = MeanOf(pixel) * Dimmed * (1 - light);
            foreach (ref byte color in pixel) color = (byte)MathF.Round(dark + color * light);
        }
        return lit;
    }

    static float MeanOf(ReadOnlySpan<byte> colors)
    {
        float sum = 0;
        foreach (byte color in colors) sum += color;
        return sum / colors.Length;
    }
}
