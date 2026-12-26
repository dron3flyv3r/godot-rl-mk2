using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GodotRL.Config;
using GodotRL.Diagnostics;
using GodotRL.Keys;
using GodotRL.Training;
using GodotRL.Training.Session;

namespace GodotRL.Tools;

/// <summary>A run's folder at one moment: its name, state and metrics so far.</summary>
public sealed class TrainingRun
{
    readonly Dictionary<Metric, Series> _series;

    TrainingRun(string folder, RunRecord record, bool isLive, IReadOnlyList<Metric> metrics, Dictionary<Metric, Series> series)
    {
        Folder = folder;
        Name = record.Name;
        IsLive = isLive;
        Finish = record.Finish;
        Algorithm = record.Algorithm;
        ContinuousActions = record.ContinuousActions;
        Metrics = metrics;
        _series = series;
    }

    public string Folder { get; }
    public string Name { get; }
    /// <summary>It was training when it was read.</summary>
    public bool IsLive { get; }
    /// <summary>Why it ended; null while it trains.</summary>
    public FinishReason? Finish { get; }
    /// <summary>The settings it trains with (<c>is PpoConfig ppo</c>); null for an algorithm this build does not know.</summary>
    public AlgorithmConfig? Algorithm { get; }
    /// <summary>How many continuous values its agents choose; null for a run that does not say.</summary>
    public int? ContinuousActions { get; }
    /// <summary>Every metric the run recorded, in the order it first did.</summary>
    public IReadOnlyList<Metric> Metrics { get; }

    public bool Has(Metric metric) => _series.ContainsKey(metric);

    /// <summary>The metric over the run's steps; empty when the run has none.</summary>
    public Series Of(Metric metric)
    {
        ArgumentNullException.ThrowIfNull(metric);
        return _series.TryGetValue(metric, out var series) ? series : new Series(metric.Label, [], []);
    }

    /// <summary>
    /// Reads the folder of one behavior (the one with run.json); throws a <see cref="DiagnosticException"/> (also written to
    /// <paramref name="diagnostics"/>) when it cannot. A run that has no metrics yet is a run without metrics.
    /// </summary>
    public static TrainingRun Load(string folder, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        var found = new DiagnosticList();
        var record = RunRecord.Read(folder, found);
        var points = record is null ? [] : ReadMetrics(Path.Combine(folder, RunFolder.Metrics), found);
        diagnostics.AddRange(found);
        if (record is null || found.HasErrors) throw new DiagnosticException(found);
        return new TrainingRun(folder, record, record.IsLiveAt(DateTime.UtcNow), points.Select(p => p.Metric).Distinct().ToArray(), SeriesOf(points));
    }

    static IReadOnlyList<MetricPoint> ReadMetrics(string path, DiagnosticList diagnostics)
    {
        if (!File.Exists(path)) return [];
        try
        {
            return MetricsWriter.Read(path);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            diagnostics.Error(MetricsWriter.BadFile, path, e.Message);
            return [];
        }
    }

    static Dictionary<Metric, Series> SeriesOf(IReadOnlyList<MetricPoint> points) =>
        points.GroupBy(p => p.Metric).ToDictionary(g => g.Key,
            g => new Series(g.Key.Label, g.Select(p => (float)p.Step).ToArray(), g.Select(p => p.Value).ToArray()));
}
