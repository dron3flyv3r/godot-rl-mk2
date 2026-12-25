using System;
using System.Buffers.Binary;
using System.Text;
using GodotRL.Data;
using GodotRL.Distributed.Wire;
using GodotRL.Keys;
using GodotRL.Training;

namespace GodotRL.Distributed.Frames;

/// <summary>
/// A fragment's steps on the wire: the step layout (wire string), the row count (i32), then each column's bytes in
/// layout order, rows × row bytes each (images as bytes, <see cref="StepTable.Stored"/>). Both sides check the layout, so a worker whose transforms add other columns is
/// refused rather than misread. Writing and reading copy column bytes only: nothing is allocated once the tables and
/// buffers have grown.
/// </summary>
internal static class StepColumns
{
    public static void Write(WireBuffer buffer, StepTable table)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        ArgumentNullException.ThrowIfNull(table);
        buffer.WriteString(table.Spec.Layout);
        buffer.WriteI32(table.Count);
        var spec = table.Spec;
        for (int c = 0; c < spec.Count; c++) buffer.WriteRaw(table.StoredBytes(c));
    }

    /// <summary>The layout as the wire writes it (u16 length, UTF-8), to compare received fragments against.</summary>
    public static byte[] LayoutBytes(StepSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);
        var buffer = new WireBuffer();
        buffer.WriteString(spec.Layout);
        return buffer.Written.ToArray();
    }

    /// <summary>
    /// The rows of <paramref name="blob"/> into <paramref name="into"/> (its count is set); throws
    /// <see cref="WireFormatException"/> when the layout is not <paramref name="layout"/> (from <see cref="LayoutBytes"/>),
    /// the byte count does not match, or an outcome is not a step outcome.
    /// </summary>
    public static void Read(ReadOnlySpan<byte> blob, ReadOnlySpan<byte> layout, StepTable into)
    {
        ArgumentNullException.ThrowIfNull(into);
        if (blob.Length < layout.Length + 4 || !blob[..layout.Length].SequenceEqual(layout))
            throw new WireFormatException($"The fragment's step layout is not this learner's ('{LayoutOf(blob)}' is not '{into.Spec.Layout}').");
        int rows = BinaryPrimitives.ReadInt32LittleEndian(blob[layout.Length..]);
        var spec = into.Spec;
        long rowBytes = 0;
        for (int c = 0; c < spec.Count; c++) rowBytes += spec.StoredRowBytesAt(c);
        var columns = blob[(layout.Length + 4)..];
        if (rows < 0 || rows * rowBytes != columns.Length)
            throw new WireFormatException($"The fragment says {rows} steps of {rowBytes} bytes, but carries {columns.Length} bytes.");
        into.Count = 0;
        into.Count = rows;
        int at = 0;
        for (int c = 0; c < spec.Count; c++)
        {
            int bytes = rows * spec.StoredRowBytesAt(c);
            into.LoadStoredBytes(c, columns.Slice(at, bytes));
            at += bytes;
        }
        CheckOutcomes(into);
    }

    static void CheckOutcomes(StepTable table)
    {
        if (!table.Spec.Has(Std.Columns.Outcome)) return;
        foreach (var outcome in table.Column(Std.Columns.Outcome))
            if (outcome is not (StepOutcome.Continued or StepOutcome.Terminated or StepOutcome.Truncated))
                throw new WireFormatException($"{(byte)outcome} is not a step outcome.");
    }

    static string LayoutOf(ReadOnlySpan<byte> blob)
    {
        if (blob.Length < 2) return "";
        int length = BinaryPrimitives.ReadUInt16LittleEndian(blob);
        return blob.Length < 2 + length ? "" : Encoding.UTF8.GetString(blob.Slice(2, length));
    }
}
