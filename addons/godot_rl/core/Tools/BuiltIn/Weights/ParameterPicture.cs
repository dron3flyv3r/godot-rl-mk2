using System.Linq;

namespace GodotRL.Tools.BuiltIn;

/// <summary>One parameter's values: how often each occurs, and the matrix itself when it is small enough to read.</summary>
static class ParameterPicture
{
    /// <summary>With more rows or columns a cell of the picture is smaller than the eye can tell apart on a page.</summary>
    public const int LargestSide = 64;

    public static Result Of(ParameterValues parameter)
    {
        var histogram = new Card(parameter.Title, Histogram.Of([.. parameter.Values])) { Hint = parameter.ShapeText };
        return CanBeRead(parameter) ? Result.Row(histogram, new Card($"{parameter.Title}, each value", MatrixOf(parameter)) { Hint = "Inputs down, units across" }) : histogram;
    }

    static bool CanBeRead(ParameterValues parameter) => parameter.IsMatrix && parameter.Shape.All(side => side <= LargestSide);

    static Heatmap MatrixOf(ParameterValues parameter) =>
        new(Numbers(parameter.Shape[0]), Numbers(parameter.Shape[1]), parameter.Values) { Scale = ColorScale.Diverging };

    static string[] Numbers(int count) => [.. Enumerable.Range(0, count).Select(i => i.ToString(System.Globalization.CultureInfo.InvariantCulture))];
}
