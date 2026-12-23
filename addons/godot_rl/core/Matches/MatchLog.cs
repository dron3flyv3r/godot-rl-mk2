using System;
using System.Collections.Generic;
using GodotRL.Distributed;
using GodotRL.Distributed.Wire;
using GodotRL.SelfPlay;

namespace GodotRL.Matches;

/// <summary>Finished matches on their way from where they are played to where training happens. Reused between shipments.</summary>
public sealed class MatchLog
{
    public static readonly ModuleChannel Channel = new("matches/finished");

    readonly WireBuffer _buffer = new();

    public bool IsEmpty => _buffer.Length == 0;
    public ReadOnlySpan<byte> Written => _buffer.Written;

    /// <param name="seconds">Game time from the match's start to its end.</param>
    public void Add(float seconds, ReadOnlySpan<FinishedSide> sides)
    {
        _buffer.WriteF32(seconds);
        _buffer.WriteU16(checked((ushort)sides.Length));
        foreach (var side in sides)
        {
            _buffer.WriteString(side.Name);
            side.Cast.Write(_buffer);
            _buffer.WriteU16(checked((ushort)side.Rank));
        }
    }

    public void Clear() => _buffer.Clear();

    /// <summary>Hands every match of a written log to <paramref name="match"/>, in the order they ended.</summary>
    public static void Read(ReadOnlyMemory<byte> written, Action<float, IReadOnlyList<FinishedSide>> match)
    {
        ArgumentNullException.ThrowIfNull(match);
        var reader = new WireReader(written);
        while (reader.Remaining > 0)
        {
            float seconds = reader.ReadF32();
            var sides = new FinishedSide[reader.ReadU16()];
            for (int i = 0; i < sides.Length; i++) sides[i] = new FinishedSide(reader.ReadString(), Cast.Read(ref reader), reader.ReadU16());
            match(seconds, sides);
        }
    }
}
