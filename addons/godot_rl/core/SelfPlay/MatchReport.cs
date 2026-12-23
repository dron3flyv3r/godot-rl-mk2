using System;
using System.Collections.Generic;
using GodotRL.Distributed.Wire;

namespace GodotRL.SelfPlay;

/// <summary>One side of a finished match: its line-up (an index into the run's), who played it, and its place (1 = first).</summary>
public readonly record struct PlayedSide(int LineUp, Cast Cast, int Rank);

/// <summary>Finished matches on their way to the league: written where they are played, once per round. Reused, so a warm one allocates nothing.</summary>
public sealed class MatchReport
{
    readonly WireBuffer _buffer = new();

    public int Matches { get; private set; }
    public bool IsEmpty => Matches == 0;
    public ReadOnlySpan<byte> Written => _buffer.Written;

    public void Add(ReadOnlySpan<PlayedSide> sides)
    {
        _buffer.WriteU16(checked((ushort)sides.Length));
        foreach (var side in sides)
        {
            _buffer.WriteU16(checked((ushort)side.LineUp));
            side.Cast.Write(_buffer);
            _buffer.WriteU16(checked((ushort)side.Rank));
        }
        Matches++;
    }

    public void Clear()
    {
        _buffer.Clear();
        Matches = 0;
    }

    /// <summary>Hands every match of a written report to <paramref name="match"/>, in the order they ended.</summary>
    public static void Read(ReadOnlyMemory<byte> written, Action<IReadOnlyList<PlayedSide>> match)
    {
        ArgumentNullException.ThrowIfNull(match);
        var reader = new WireReader(written);
        while (reader.Remaining > 0)
        {
            var sides = new PlayedSide[reader.ReadU16()];
            for (int i = 0; i < sides.Length; i++) sides[i] = new PlayedSide(reader.ReadU16(), Cast.Read(ref reader), reader.ReadU16());
            match(sides);
        }
    }
}
