using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using GodotRL.Distributed.Layout;

namespace GodotRL.Distributed.Calibration;

/// <summary>
/// The calibrated layouts of this machine, in a JSON file (<c>user://godot_rl/layouts.json</c> in a game), one entry per
/// scene. An entry answers only for the exact <see cref="LayoutKey"/> it was measured for (scene, signature hash, cores,
/// plugin version) and the same <see cref="CalibrationBudget"/>: when any part changed it is stale, and <see cref="Find"/>
/// returns nothing. A missing or unreadable file is an empty cache.
/// </summary>
public sealed class LayoutCache(string path)
{
    const int Version = 1;
    const string Entries = "entries", Scene = "scene", Signature = "signature", Cores = "cores", Plugin = "plugin", Workers = "workers",
        Copies = "copies", Speedup = "speedup", AgentsPerCopy = "agents_per_copy", CappedAt = "capped_at", Uncapped = "uncapped_speedup",
        NextWorkers = "next_workers", Isolation = "isolation", IsolationReason = "isolation_reason", At = "calibrated_at", Budget = "budget",
        StepsPerUpdate = "steps_per_update", Floor = "floor",
        AllowLarger = "allow_larger", Trials = "trials", StepsPerSecond = "steps_per_second";

    public string Path { get; } = path;

    /// <summary>The outcome measured for exactly <paramref name="key"/> under <paramref name="budget"/>; null when none or stale.</summary>
    public CalibrationOutcome? Find(LayoutKey key, CalibrationBudget budget)
    {
        foreach (var entry in Read())
            if (entry.Key == key && entry.Budget == budget) return entry.Outcome;
        return null;
    }

    /// <summary>Keeps <paramref name="outcome"/>, measured for <paramref name="key"/> under <paramref name="budget"/>, replacing the scene's older entry.</summary>
    public void Store(LayoutKey key, CalibrationBudget budget, CalibrationOutcome outcome)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        if (!outcome.Succeeded) throw new ArgumentException("A failed calibration is not cached.", nameof(outcome));
        var entries = Read();
        entries.RemoveAll(entry => entry.Key.Scene == key.Scene);
        entries.Add(new Entry(key, budget, outcome));
        Write(entries);
    }

    /// <summary>Drops the scene's entry (a Recalibrate request).</summary>
    public void Forget(string scene)
    {
        var entries = Read();
        if (entries.RemoveAll(entry => entry.Key.Scene == scene) > 0) Write(entries);
    }

    List<Entry> Read()
    {
        var entries = new List<Entry>();
        if (!File.Exists(Path)) return entries;
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllBytes(Path));
            var root = document.RootElement;
            if (root.GetProperty("version").GetInt32() != Version) return entries;
            foreach (var element in root.GetProperty(Entries).EnumerateArray()) entries.Add(ReadEntry(element));
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException or FormatException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            entries.Clear();
        }
        return entries;
    }

    static Entry ReadEntry(JsonElement e)
    {
        var key = new LayoutKey(e.GetProperty(Scene).GetString()!, e.GetProperty(Signature).GetString()!, e.GetProperty(Cores).GetInt32(), e.GetProperty(Plugin).GetString()!);
        var budget = e.GetProperty(Budget);
        var stored = new CalibrationBudget(budget.GetProperty(StepsPerUpdate).GetInt32(), budget.GetProperty(Floor).GetInt32(), budget.GetProperty(AllowLarger).GetBoolean());
        var trials = new List<CalibrationTrial>();
        foreach (var trial in e.GetProperty(Trials).EnumerateArray())
            trials.Add(new CalibrationTrial(new WorkerLayout(trial.GetProperty(Workers).GetInt32(), trial.GetProperty(Copies).GetInt32()),
                trial.GetProperty(StepsPerSecond).GetSingle(), trial.GetProperty(Speedup).GetSingle()));
        int? capped = e.TryGetProperty(CappedAt, out var cap) ? cap.GetInt32() : null;
        var outcome = new CalibrationOutcome(new WorkerLayout(e.GetProperty(Workers).GetInt32(), e.GetProperty(Copies).GetInt32()),
            e.GetProperty(Speedup).GetSingle(), e.GetProperty(AgentsPerCopy).GetInt32(), trials, capped,
            e.TryGetProperty(Uncapped, out var uncapped) ? uncapped.GetSingle() : 0f, ReadIsolation(e),
            DateTimeOffset.FromUnixTimeSeconds(e.GetProperty(At).GetInt64()))
        {
            NextWorkers = e.TryGetProperty(NextWorkers, out var next) ? next.GetInt32() : null,
        };
        return new Entry(key, stored, outcome);
    }

    static IsolationVerdict ReadIsolation(JsonElement e)
    {
        var state = Enum.Parse<IsolationState>(e.GetProperty(Isolation).GetString()!);
        if (!Enum.IsDefined(state)) throw new FormatException($"{state} is not an isolation state.");
        return new IsolationVerdict(state, e.TryGetProperty(IsolationReason, out var reason) ? reason.GetString() ?? "" : "");
    }

    void Write(List<Entry> entries)
    {
        string? folder = System.IO.Path.GetDirectoryName(Path);
        if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
        string temp = Path + ".tmp";
        using (var stream = File.Create(temp))
        using (var json = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            json.WriteStartObject();
            json.WriteNumber("version", Version);
            json.WriteStartArray(Entries);
            foreach (var entry in entries) WriteEntry(json, entry);
            json.WriteEndArray();
            json.WriteEndObject();
        }
        File.Move(temp, Path, overwrite: true);
    }

    static void WriteEntry(Utf8JsonWriter json, Entry entry)
    {
        var (key, budget, outcome) = (entry.Key, entry.Budget, entry.Outcome);
        json.WriteStartObject();
        json.WriteString(Scene, key.Scene);
        json.WriteString(Signature, key.SignatureHash);
        json.WriteNumber(Cores, key.Cores);
        json.WriteString(Plugin, key.PluginVersion);
        json.WriteNumber(Workers, outcome.Layout.Workers);
        json.WriteNumber(Copies, outcome.Layout.CopiesPerWorker);
        json.WriteNumber(Speedup, outcome.Speedup);
        json.WriteNumber(AgentsPerCopy, outcome.AgentsPerCopy);
        if (outcome.CappedAtWorkers is { } capped)
        {
            json.WriteNumber(CappedAt, capped);
            json.WriteNumber(Uncapped, outcome.UncappedSpeedup);
        }
        if (outcome.NextWorkers is { } nextWorkers) json.WriteNumber(NextWorkers, nextWorkers);
        json.WriteString(Isolation, outcome.Isolation.State.ToString());
        if (!string.IsNullOrEmpty(outcome.Isolation.Reason)) json.WriteString(IsolationReason, outcome.Isolation.Reason);
        json.WriteNumber(At, outcome.CalibratedAt.ToUnixTimeSeconds());
        json.WriteStartObject(Budget);
        json.WriteNumber(StepsPerUpdate, budget.StepsPerUpdate);
        json.WriteNumber(Floor, budget.FloorPerAgent);
        json.WriteBoolean(AllowLarger, budget.AllowLargerUpdates);
        json.WriteEndObject();
        json.WriteStartArray(Trials);
        foreach (var trial in outcome.Trials)
        {
            json.WriteStartObject();
            json.WriteNumber(Workers, trial.Layout.Workers);
            json.WriteNumber(Copies, trial.Layout.CopiesPerWorker);
            json.WriteNumber(StepsPerSecond, trial.StepsPerSecond);
            json.WriteNumber(Speedup, trial.Speedup);
            json.WriteEndObject();
        }
        json.WriteEndArray();
        json.WriteEndObject();
    }

    readonly record struct Entry(LayoutKey Key, CalibrationBudget Budget, CalibrationOutcome Outcome);
}
