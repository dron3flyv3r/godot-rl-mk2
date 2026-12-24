using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using GodotRL.Discovery;
using GodotRL.Distributed.Layout;
using GodotRL.Training.Session;

namespace GodotRL.Distributed.Calibration;

/// <summary>
/// The calibrated layouts of this machine, in a JSON file (<see cref="Format.Path"/> in a game), one entry per scene and
/// <see cref="FixedNumbers"/>. An entry answers only for the exact <see cref="LayoutKey"/> it was measured for (scene,
/// signature hash, cores, plugin version), the same <see cref="CalibrationBudget"/> and the same numbers held by hand:
/// when any part changed it is stale, and <see cref="Find"/> returns nothing. A missing or unreadable file, or one of another <see cref="Format.Version"/>, is an empty cache. The
/// editor reads the same file (<c>layout_cache.gd</c>, which mirrors <see cref="Keys"/> and <see cref="Format"/>).
/// </summary>
public sealed class LayoutCache(string path)
{
    /// <summary>The file's version and where a game keeps it.</summary>
    [GdMirror("res://addons/godot_rl/editor/launcher/layout_cache.gd", Member = "")]
    public static class Format
    {
        public const int Version = 3;
        public const string Path = "user://godot_rl/layouts.json";
    }

    /// <summary>The names in the file: the root, an entry, its budget and its trials.</summary>
    [GdMirror("res://addons/godot_rl/editor/launcher/layout_cache.gd", Member = "RLKeys")]
    public static class Keys
    {
        public const string Version = "version";
        public const string Entries = "entries";
        public const string Scene = "scene";
        public const string Signature = "signature";
        public const string Cores = "cores";
        public const string Plugin = "plugin";
        public const string Workers = "workers";
        public const string Copies = "copies";
        public const string Speedup = "speedup";
        public const string AgentsPerCopy = "agents_per_copy";
        public const string CappedAt = "capped_at";
        public const string UncappedSpeedup = "uncapped_speedup";
        public const string NextWorkers = "next_workers";
        public const string NextCopies = "next_copies";
        public const string Isolation = "isolation";
        public const string IsolationReason = "isolation_reason";
        public const string CalibratedAt = "calibrated_at";
        public const string Budget = "budget";
        public const string StepsPerUpdate = "steps_per_update";
        public const string Floor = "floor";
        public const string AllowLarger = "allow_larger";
        public const string Trials = "trials";
        public const string StepsPerSecond = "steps_per_second";
        public const string Failure = "failure";
        public const string FixedWorkers = "fixed_workers";
        public const string FixedCopies = "fixed_copies";
    }

    public string Path { get; } = path;

    /// <summary>
    /// The outcome measured for exactly <paramref name="key"/> under <paramref name="budget"/>, holding
    /// <paramref name="fixedNumbers"/>; null when none or stale.
    /// </summary>
    public CalibrationOutcome? Find(LayoutKey key, CalibrationBudget budget, FixedNumbers fixedNumbers = default)
    {
        foreach (var entry in Read())
            if (entry.Key == key && entry.Budget == budget && entry.Fixed == fixedNumbers) return entry.Outcome;
        return null;
    }

    /// <summary>
    /// Keeps <paramref name="outcome"/>, measured for <paramref name="key"/> under <paramref name="budget"/> holding
    /// <paramref name="fixedNumbers"/>, replacing the scene's older entry for the same numbers.
    /// </summary>
    public void Store(LayoutKey key, CalibrationBudget budget, FixedNumbers fixedNumbers, CalibrationOutcome outcome)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        if (!outcome.Succeeded) throw new ArgumentException("A failed calibration is not cached.", nameof(outcome));
        var entries = Read();
        entries.RemoveAll(entry => entry.Key.Scene == key.Scene && entry.Fixed == fixedNumbers);
        entries.Add(new Entry(key, budget, fixedNumbers, outcome));
        Write(entries);
    }

    /// <summary>Drops the scene's entry for <paramref name="fixedNumbers"/> (a Recalibrate request, or a stale entry).</summary>
    public void Forget(string scene, FixedNumbers fixedNumbers = default)
    {
        var entries = Read();
        if (entries.RemoveAll(entry => entry.Key.Scene == scene && entry.Fixed == fixedNumbers) > 0) Write(entries);
    }

    List<Entry> Read()
    {
        var entries = new List<Entry>();
        if (!File.Exists(Path)) return entries;
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllBytes(Path));
            var root = document.RootElement;
            if (root.GetProperty(Keys.Version).GetInt32() != Format.Version) return entries;
            foreach (var element in root.GetProperty(Keys.Entries).EnumerateArray()) entries.Add(ReadEntry(element));
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException or FormatException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            entries.Clear();
        }
        return entries;
    }

    static Entry ReadEntry(JsonElement e)
    {
        var key = new LayoutKey(e.GetProperty(Keys.Scene).GetString()!, e.GetProperty(Keys.Signature).GetString()!, e.GetProperty(Keys.Cores).GetInt32(), e.GetProperty(Keys.Plugin).GetString()!);
        var budget = e.GetProperty(Keys.Budget);
        var stored = new CalibrationBudget(budget.GetProperty(Keys.StepsPerUpdate).GetInt32(), budget.GetProperty(Keys.Floor).GetInt32(), budget.GetProperty(Keys.AllowLarger).GetBoolean());
        var trials = new List<CalibrationTrial>();
        foreach (var trial in e.GetProperty(Keys.Trials).EnumerateArray()) trials.Add(ReadTrial(trial));
        var outcome = new CalibrationOutcome(new WorkerLayout(e.GetProperty(Keys.Workers).GetInt32(), e.GetProperty(Keys.Copies).GetInt32()),
            e.GetProperty(Keys.Speedup).GetSingle(), e.GetProperty(Keys.AgentsPerCopy).GetInt32(), trials, WholeOrNull(e, Keys.CappedAt),
            e.TryGetProperty(Keys.UncappedSpeedup, out var uncapped) ? uncapped.GetSingle() : 0f, ReadIsolation(e),
            DateTimeOffset.FromUnixTimeSeconds(e.GetProperty(Keys.CalibratedAt).GetInt64()))
        {
            NextLayout = WholeOrNull(e, Keys.NextWorkers) is { } nextWorkers && WholeOrNull(e, Keys.NextCopies) is { } nextCopies
                ? new WorkerLayout(nextWorkers, nextCopies)
                : null,
        };
        var fixedNumbers = new FixedNumbers(WholeOrNull(e, Keys.FixedWorkers), WholeOrNull(e, Keys.FixedCopies));
        return new Entry(key, stored, fixedNumbers, outcome);
    }

    static int? WholeOrNull(JsonElement e, string name) => e.TryGetProperty(name, out var value) ? value.GetInt32() : null;

    static IsolationVerdict ReadIsolation(JsonElement e) =>
        new(StateOf(e.GetProperty(Keys.Isolation).GetString()!), e.TryGetProperty(Keys.IsolationReason, out var reason) ? reason.GetString() ?? "" : "");

    /// <summary>The state written as <paramref name="id"/> (<see cref="RunFolder.IdOf"/>: <c>inconclusive</c>).</summary>
    static IsolationState StateOf(string id)
    {
        foreach (var state in Enum.GetValues<IsolationState>())
            if (RunFolder.IdOf(state) == id) return state;
        throw new FormatException($"'{id}' is not an isolation state.");
    }

    static CalibrationTrial ReadTrial(JsonElement trial) => new(
        new WorkerLayout(trial.GetProperty(Keys.Workers).GetInt32(), trial.GetProperty(Keys.Copies).GetInt32()),
        trial.GetProperty(Keys.StepsPerSecond).GetSingle(), trial.GetProperty(Keys.Speedup).GetSingle(),
        trial.TryGetProperty(Keys.Failure, out var failure) ? failure.GetString() : null);

    void Write(List<Entry> entries)
    {
        string? folder = System.IO.Path.GetDirectoryName(Path);
        if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
        string temp = Path + ".tmp";
        using (var stream = File.Create(temp))
        using (var json = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            json.WriteStartObject();
            json.WriteNumber(Keys.Version, Format.Version);
            json.WriteStartArray(Keys.Entries);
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
        json.WriteString(Keys.Scene, key.Scene);
        json.WriteString(Keys.Signature, key.SignatureHash);
        json.WriteNumber(Keys.Cores, key.Cores);
        json.WriteString(Keys.Plugin, key.PluginVersion);
        if (entry.Fixed.Workers is { } fixedWorkers) json.WriteNumber(Keys.FixedWorkers, fixedWorkers);
        if (entry.Fixed.Copies is { } fixedCopies) json.WriteNumber(Keys.FixedCopies, fixedCopies);
        json.WriteNumber(Keys.Workers, outcome.Layout.Workers);
        json.WriteNumber(Keys.Copies, outcome.Layout.CopiesPerWorker);
        json.WriteNumber(Keys.Speedup, outcome.Speedup);
        json.WriteNumber(Keys.AgentsPerCopy, outcome.AgentsPerCopy);
        if (outcome.CappedAtWorkers is { } capped)
        {
            json.WriteNumber(Keys.CappedAt, capped);
            json.WriteNumber(Keys.UncappedSpeedup, outcome.UncappedSpeedup);
        }
        if (outcome.NextLayout is { } next)
        {
            json.WriteNumber(Keys.NextWorkers, next.Workers);
            json.WriteNumber(Keys.NextCopies, next.CopiesPerWorker);
        }
        json.WriteString(Keys.Isolation, RunFolder.IdOf(outcome.Isolation.State));
        if (!string.IsNullOrEmpty(outcome.Isolation.Reason)) json.WriteString(Keys.IsolationReason, outcome.Isolation.Reason);
        json.WriteNumber(Keys.CalibratedAt, outcome.CalibratedAt.ToUnixTimeSeconds());
        json.WriteStartObject(Keys.Budget);
        json.WriteNumber(Keys.StepsPerUpdate, budget.StepsPerUpdate);
        json.WriteNumber(Keys.Floor, budget.FloorPerAgent);
        json.WriteBoolean(Keys.AllowLarger, budget.AllowLargerUpdates);
        json.WriteEndObject();
        json.WriteStartArray(Keys.Trials);
        foreach (var trial in outcome.Trials)
        {
            json.WriteStartObject();
            json.WriteNumber(Keys.Workers, trial.Layout.Workers);
            json.WriteNumber(Keys.Copies, trial.Layout.CopiesPerWorker);
            json.WriteNumber(Keys.StepsPerSecond, trial.StepsPerSecond);
            json.WriteNumber(Keys.Speedup, trial.Speedup);
            if (trial.Failure is { } failure) json.WriteString(Keys.Failure, failure);
            json.WriteEndObject();
        }
        json.WriteEndArray();
        json.WriteEndObject();
    }

    readonly record struct Entry(LayoutKey Key, CalibrationBudget Budget, FixedNumbers Fixed, CalibrationOutcome Outcome);
}
