using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using GodotRL.Config;
using GodotRL.Diagnostics;
using GodotRL.Discovery;
using GodotRL.State;

namespace GodotRL.Training.Session;

/// <summary>
/// What a run is, written as run.json's <c>run</c> section: its name, behavior, scene, seed, when it started, and the
/// algorithm it trains with (the catalog id, every setting and the summary rows, through the config's schema, so a new
/// algorithm or optimizer setting appears with no edit here). Saved in checkpoints, so a resumed run keeps its name and start. It
/// writes the run, behavior and scene into every model's header (<see cref="ModelOrigin"/>).
/// </summary>
public sealed class RunDescription(string behavior) : TrainingCallback, IStateful, IRunSection
{
    public const string Section = "run";

    /// <summary>The keys of the <c>run</c> section; a key whose value is unknown is left out.</summary>
    [GdMirror("res://addons/godot_rl/runtime/training/sections/rl_run_description.gd", Member = "RLKeys")]
    public static class Keys
    {
        public const string Section = RunDescription.Section, Name = "name", From = "from", Behavior = "behavior", Scene = "scene",
            Seed = "seed", Started = "started", Algorithm = "algorithm", AlgorithmLabel = "algorithm_label",
            AlgorithmSettings = "algorithm_settings", AlgorithmSummary = "algorithm_summary";
    }

    public static readonly RunSectionKey SectionKey = new(Section);

    public RunSectionKey Key => SectionKey;
    public string Behavior { get; } = behavior;
    /// <summary>The run's name, a launcher's label; empty: the run is known by its folder (the name is then left out).</summary>
    public string RunName { get; set; } = "";
    /// <summary>The run and the time into it this one went on from; empty for a run that began at the beginning.</summary>
    public string From { get; set; } = "";
    /// <summary>The scene that was trained (<c>res://…</c>); empty when there is none (a headless environment).</summary>
    public string Scene { get; init; } = "";
    public long? Seed { get; init; }
    /// <summary>The config the session trains with; null for a trainer factory that is not an algorithm config.</summary>
    public AlgorithmConfig? Algorithm { get; init; }
    /// <summary>When the run was made (UTC); a resumed run keeps its first start, one that goes on from another run has its own.</summary>
    public DateTime Started { get; private set; } = DateTime.UtcNow;

    bool _wentOnFromAnother;

    /// <summary>
    /// The checkpoint a new run goes on from describes the run it came from. One of its own after the first update makes a
    /// resume find this run's name, start and origin.
    /// </summary>
    public override void OnTrainingStarted(TrainingContext ctx)
    {
        if (_wentOnFromAnother) ctx.RequestCheckpoint();
    }

    public override void OnExport(IDictionary<string, string> metadata, TrainingContext ctx)
    {
        metadata[ModelOrigin.Behavior] = Behavior;
        if (RunName.Length > 0) metadata[ModelOrigin.Run] = RunName;
        if (Scene.Length > 0) metadata[ModelOrigin.Scene] = Scene;
    }

    public void Write(Utf8JsonWriter json)
    {
        if (RunName.Length > 0) json.WriteString(Keys.Name, RunName);
        if (From.Length > 0) json.WriteString(Keys.From, From);
        json.WriteString(Keys.Behavior, Behavior);
        if (Scene.Length > 0) json.WriteString(Keys.Scene, Scene);
        if (Seed is { } seed) json.WriteNumber(Keys.Seed, seed);
        json.WriteString(Keys.Started, Started.ToString("o", CultureInfo.InvariantCulture));
        if (Algorithm is not { } config) return;
        var kind = AlgorithmKind.For(config);
        json.WriteString(Keys.Algorithm, kind.Id);
        json.WriteString(Keys.AlgorithmLabel, kind.Label);
        var schema = ConfigSchema.Of(config.GetType());
        json.WritePropertyName(Keys.AlgorithmSettings);
        schema.WriteJson(json, config);
        json.WriteStartObject(Keys.AlgorithmSummary);
        foreach (var row in schema.Summary(config)) json.WriteString(row.Label, row.Value);
        json.WriteEndObject();
    }

    /// <summary>
    /// The settings a <c>run</c> section holds, as the config they were written from; null without an algorithm this build knows. A setting
    /// that does not fit any more has its default.
    /// </summary>
    public static AlgorithmConfig? AlgorithmIn(JsonElement run)
    {
        if (run.ValueKind != JsonValueKind.Object || !run.TryGetProperty(Keys.Algorithm, out var id) || id.ValueKind != JsonValueKind.String) return null;
        if (!run.TryGetProperty(Keys.AlgorithmSettings, out var settings) || settings.ValueKind != JsonValueKind.Object) return null;
        if (!Catalog<AlgorithmKind>.TryGet(id.GetString()!, out var kind)) return null;
        return (AlgorithmConfig)ConfigSchema.Of(kind.ConfigType).ReadJson(settings, Activator.CreateInstance(kind.ConfigType)!, new DiagnosticList());
    }

    public void Save(StateWriter w)
    {
        w.Text("name", RunName);
        w.Text("from", From);
        w.Long("started_ticks", Started.Ticks);
    }

    /// <summary>A run that was just made from another one's checkpoint keeps its own name, start and origin.</summary>
    public void Load(StateReader r)
    {
        string name = r.Text("name"), from = r.Has("from") ? r.Text("from") : "";
        var started = new DateTime(r.Long("started_ticks"), DateTimeKind.Utc);
        if (From.Length > 0)
        {
            _wentOnFromAnother = true;
            return;
        }
        RunName = name;
        From = from;
        Started = started;
    }
}
