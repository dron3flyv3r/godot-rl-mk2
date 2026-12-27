using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using GodotRL.Diagnostics;
using GodotRL.Training;

namespace GodotRL.Tools;

/// <summary>
/// The steps of a recording, put together to episodes. A record that is not whole ends the reading without a word (the game was closed while it
/// wrote), one that makes no sense with a warning. Each observation is read into the bytes that stay in memory, so loading needs no second copy.
/// </summary>
internal sealed class RecordingReader(Stream stream, RecordingHeader header, string path, DiagnosticList diagnostics)
{
    const int StepsBetweenCancelChecks = 256;

    readonly RecordingFrames _frames = new(header);
    readonly Dictionary<(ushort Agent, uint Episode), RecordedEpisode> _open = [];
    readonly List<RecordedEpisode> _episodes = [];
    int _steps;

    public IReadOnlyList<RecordedEpisode> Read(CancellationToken cancellation)
    {
        long left = stream.Length - stream.Position;
        Span<byte> key = stackalloc byte[RecordingFrames.KeyBytes];
        while (left >= key.Length)
        {
            stream.ReadExactly(key);
            long size = _frames.BytesOf(key[0]);
            if (size == 0)
            {
                Damaged($"there is a record of the unknown kind {key[0]}");
                break;
            }
            if (size > left) break;
            left -= size;
            var whose = (BinaryPrimitives.ReadUInt16LittleEndian(key[1..]), BinaryPrimitives.ReadUInt32LittleEndian(key[3..]));
            if (key[0] == RecordingFrames.Step)
            {
                if (_steps++ % StepsBetweenCancelChecks == 0) cancellation.ThrowIfCancellationRequested();
                ReadStep(whose);
            }
            else if (!ReadEnd(whose)) break;
        }
        return _episodes;
    }

    void ReadStep((ushort Agent, uint Episode) whose)
    {
        Span<byte> number = stackalloc byte[RecordingFrames.StepStartBytes - RecordingFrames.KeyBytes];
        stream.ReadExactly(number);
        var packed = new byte[_frames.ObservationBytes];
        stream.ReadExactly(packed);
        var mask = new byte[_frames.MaskBytes];
        stream.ReadExactly(mask);
        var action = new float[_frames.ActionValues];
        stream.ReadExactly(MemoryMarshal.AsBytes(action.AsSpan()));
        if (!_open.TryGetValue(whose, out var episode))
        {
            _open[whose] = episode = new RecordedEpisode(_episodes.Count + 1, whose.Agent);
            _episodes.Add(episode);
        }
        episode.Reward(ReadFloat());
        episode.Add(packed, mask, action);
    }

    /// <summary>False when the result is none the game can give.</summary>
    bool ReadEnd((ushort Agent, uint Episode) whose)
    {
        int result = stream.ReadByte();
        float reward = ReadFloat();
        if (EndingOf((EpisodeResult)result) is not { } ending)
        {
            Damaged($"an episode ended with the unknown result {result}");
            return false;
        }
        if (!_open.Remove(whose, out var episode)) return true;
        episode.Reward(reward);
        episode.Ending = ending;
        return true;
    }

    static EpisodeEnding? EndingOf(EpisodeResult result) => result switch
    {
        EpisodeResult.None => EpisodeEnding.Ended,
        EpisodeResult.Success => EpisodeEnding.Success,
        EpisodeResult.Failure => EpisodeEnding.Failure,
        EpisodeResult.Draw => EpisodeEnding.Draw,
        _ => null,
    };

    float ReadFloat()
    {
        Span<byte> value = stackalloc byte[sizeof(float)];
        stream.ReadExactly(value);
        return BinaryPrimitives.ReadSingleLittleEndian(value);
    }

    void Damaged(string what) => diagnostics.Warn(RecordingCodes.Damaged, path, $"After step {_steps} {what}; the {_steps} steps before it are used.");
}
