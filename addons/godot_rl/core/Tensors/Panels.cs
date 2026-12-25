using System;

namespace GodotRL.Tensors;

/// <summary>
/// Matrices laid out for <see cref="MicroKernel"/>: the columns in panels of <see cref="MicroKernel.Width"/>, each panel
/// row after row, the last panel filled up. Small kernels then read memory in order and never meet a partial vector.
/// </summary>
internal static class Panels
{
    public static int Count(int columns) => (columns + MicroKernel.Width - 1) / MicroKernel.Width;

    /// <summary>Values of a packed <c>[rows, columns]</c> matrix.</summary>
    public static int Size(int rows, int columns) => rows * Count(columns) * MicroKernel.Width;

    /// <summary>Packs panels <paramref name="from"/> to <paramref name="to"/> of <c>[rows, columns]</c>.</summary>
    public static void Pack(ReadOnlySpan<float> matrix, int rows, int columns, Span<float> panels, int from, int to)
    {
        int width = MicroKernel.Width;
        for (int panel = from; panel < to; panel++)
        {
            int first = panel * width, count = Math.Min(width, columns - first);
            CopyColumns(matrix[first..], columns, rows, count, panels.Slice(panel * rows * width, rows * width));
        }
    }

    public static void Pack(ReadOnlySpan<float> matrix, int rows, int columns, Span<float> panels) =>
        Pack(matrix, rows, columns, panels, 0, Count(columns));

    /// <summary>Copies the first <paramref name="count"/> columns of rows <paramref name="stride"/> apart into one panel.</summary>
    public static void CopyColumns(ReadOnlySpan<float> matrix, int stride, int rows, int count, Span<float> panel)
    {
        int width = MicroKernel.Width;
        for (int r = 0; r < rows; r++)
        {
            var row = panel.Slice(r * width, width);
            matrix.Slice(r * stride, count).CopyTo(row);
            row[count..].Clear();
        }
    }

    /// <summary>Packs the transpose of <c>[rows, columns]</c>: panels of its rows.</summary>
    public static void PackTransposed(ReadOnlySpan<float> matrix, int rows, int columns, Span<float> panels)
    {
        int width = MicroKernel.Width;
        panels[..Size(columns, rows)].Clear();
        for (int r = 0; r < rows; r++)
        {
            var row = matrix.Slice(r * columns, columns);
            var panel = panels.Slice(r / width * columns * width, columns * width);
            for (int c = 0, at = r % width; c < columns; c++, at += width) panel[at] = row[c];
        }
    }

    /// <summary>
    /// One row filled up to whole panels to add after a sum: <paramref name="row"/>, or, when it is empty, values that
    /// change nothing (see <see cref="PanelRow.Nothing"/>).
    /// </summary>
    public static void PackAdded(ReadOnlySpan<float> row, int columns, Span<float> panels)
    {
        var padded = panels[..Size(1, columns)];
        padded.Fill(-0f);
        row.CopyTo(padded);
    }
}
