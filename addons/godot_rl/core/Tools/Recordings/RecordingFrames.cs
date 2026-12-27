using System;
using GodotRL.Data;
using GodotRL.Observations;

namespace GodotRL.Tools;

/// <summary>The sizes of a recording's two kinds of record after its header, and where their values are.</summary>
internal sealed class RecordingFrames
{
    public const byte Step = 1, End = 2;

    /// <summary>u8 kind, u16 agent, u32 episode: how both kinds start.</summary>
    public const int KeyBytes = 7;

    /// <summary>u8 result, f32 reward.</summary>
    public const int EndBytes = KeyBytes + 5;

    /// <summary>The key, u32 step.</summary>
    public const int StepStartBytes = KeyBytes + 4;

    public RecordingFrames(RecordingHeader header)
    {
        ObservationBytes = RowPacking.Of(header.Observations)?.RowBytes ?? checked(header.Observations.TotalSize * sizeof(float));
        ActionValues = header.Actions.Layout.ValueSize;
        MaskBytes = RecordedMask.BytesOf(header.Actions);
        StepBytes = (long)StepStartBytes + ObservationBytes + MaskBytes + ((long)ActionValues + 1) * sizeof(float);
    }

    public int ObservationBytes { get; }
    public int MaskBytes { get; }
    public int ActionValues { get; }
    public long StepBytes { get; }

    /// <summary>The whole record's bytes; 0 for a kind there is none of.</summary>
    public long BytesOf(byte kind) => kind == Step ? StepBytes : kind == End ? EndBytes : 0;
}
