using System;
using System.Globalization;
using GodotRL.Diagnostics;
using GodotRL.State;
using GodotRL.Training;

namespace GodotRL.Distributed.Frames;

/// <summary>
/// What a worker's scene reported between two fragments: its ended episodes (<see cref="EpisodeSummary.Write"/>, children
/// <c>episodes/0</c>, <c>episodes/1</c>, …) and its game metrics (<see cref="GameMetrics.Write"/>, child <c>metrics</c>),
/// as one state blob in the fragment. The learner hands them to its session as if its own agents had reported them, so
/// the metrics files, progress and the curriculum see every worker's episodes.
/// </summary>
internal sealed class SceneReports
{
    const string Count = "count", Episodes = "episodes", Metrics = "metrics";

    StateWriter _writer = new();
    int _episodes;

    /// <summary>Writes it now: its sources are valid during the call only.</summary>
    public void Add(in EpisodeSummary episode)
    {
        episode.Write(_writer.Child(Episodes).Child(_episodes.ToString(CultureInfo.InvariantCulture)));
        _episodes++;
    }

    /// <summary>The blob of everything added since the last call, plus <paramref name="metrics"/>, which is cleared.</summary>
    public byte[] Take(GameMetrics metrics)
    {
        ArgumentNullException.ThrowIfNull(metrics);
        if (_episodes == 0 && metrics.Count == 0) return [];
        _writer.Long(Count, _episodes);
        metrics.Write(_writer.Child(Metrics));
        metrics.Clear();
        var bytes = _writer.ToBytes();
        _writer = new StateWriter();
        _episodes = 0;
        return bytes;
    }

    /// <summary>Each episode (tagged with <paramref name="worker"/>, where it was played), then each metric of <paramref name="blob"/>, into <paramref name="session"/>.</summary>
    public static void Replay(ReadOnlyMemory<byte> blob, int worker, TrainingSession session, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (blob.IsEmpty) return;
        var reader = StateReader.FromBytes(blob, diagnostics);
        long count = reader.Long(Count);
        var episodes = reader.Child(Episodes);
        for (long i = 0; i < count; i++)
            session.OnEpisodeEnded(EpisodeSummary.Read(episodes.Child(i.ToString(CultureInfo.InvariantCulture))) with { Worker = worker });
        var metrics = new GameMetrics();
        metrics.Read(reader.Child(Metrics));
        for (int i = 0; i < metrics.Count; i++)
        {
            var (metric, value, version) = metrics[i];
            session.Record(metric, value, version);
        }
    }
}
