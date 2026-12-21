using System;
using System.Collections.Generic;
using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Calibration;

/// <summary>
/// What copy 0 of every copies node did during a trial worker's isolation probe (<see cref="ICopyProbe"/>): one
/// <see cref="CopyTrack"/> per agent in copy 0, over the probe's <see cref="Ticks"/> physics ticks, while every agent acted
/// by <see cref="ScriptedActions"/>. Two traces of the same scene and seed match when copy 0 cannot be reached by anything
/// else; <see cref="CopyIsolation"/> compares them. Travels in the worker's <see cref="TrialReport"/>.
/// </summary>
public sealed class CopyTrace
{
    /// <summary>The most agents a trace follows (the first ones met), which bounds the report's size.</summary>
    public const int MaxTracks = 64;

    readonly List<CopyTrack> _tracks = new();

    public IReadOnlyList<CopyTrack> Tracks => _tracks;
    /// <summary>The physics ticks the probe ran.</summary>
    public int Ticks { get; set; }
    /// <summary>True when the probe ran all the ticks it was asked for; false when it was stopped early.</summary>
    public bool Complete { get; set; }

    /// <summary>The track of the agent at <paramref name="agent"/> in copy 0 of <paramref name="copies"/>; null when it is not followed.</summary>
    public CopyTrack? Find(string copies, string agent)
    {
        foreach (var track in _tracks)
            if (track.Copies == copies && track.Agent == agent) return track;
        return null;
    }

    /// <summary>Starts following an agent; null once <see cref="MaxTracks"/> agents are followed.</summary>
    public CopyTrack? Follow(string copies, string agent)
    {
        if (Find(copies, agent) is { } known) return known;
        if (_tracks.Count == MaxTracks) return null;
        var track = new CopyTrack(copies, agent);
        _tracks.Add(track);
        return track;
    }

    public void Write(WireBuffer buffer)
    {
        buffer.WriteI32(Ticks);
        buffer.WriteBool(Complete);
        buffer.WriteI32(_tracks.Count);
        foreach (var track in _tracks)
        {
            buffer.WriteString(track.Copies);
            buffer.WriteString(track.Agent);
            var values = track.Values;
            buffer.WriteI32(values.Length);
            foreach (float value in values) buffer.WriteF32(value);
        }
    }

    public static CopyTrace Read(ref WireReader reader)
    {
        var trace = new CopyTrace { Ticks = reader.ReadI32(), Complete = reader.ReadBool() };
        int tracks = reader.ReadI32();
        if (tracks < 0 || tracks > MaxTracks) throw new WireFormatException($"A copy trace holds at most {MaxTracks} tracks, not {tracks}.");
        for (int i = 0; i < tracks; i++)
        {
            var track = new CopyTrack(reader.ReadString(), reader.ReadString());
            int count = reader.ReadI32();
            if (count < 0 || count % CopyTrack.Width != 0) throw new WireFormatException($"A copy track cannot hold {count} numbers.");
            var values = new float[count];
            for (int v = 0; v < count; v++) values[v] = reader.ReadF32();
            track.AddValues(values);
            trace._tracks.Add(track);
        }
        return trace;
    }
}
