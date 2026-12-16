using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using GodotRL.Discovery;
using GodotRL.Models;

namespace GodotRL.Training.Session;

/// <summary>
/// A run's folder layout: <c>model.rlmodel</c>, <c>best.rlmodel</c>, <c>best_stage_&lt;n&gt;.rlmodel</c>,
/// <c>stage_&lt;n&gt;_complete.rlmodel</c>, <c>metrics.bin</c>, <c>checkpoints/update_&lt;n&gt;.rlckpt</c>, <c>run.json</c>.
/// Atomic writes. run.json holds the status and one object per <see cref="IRunJsonSection"/> described here. The
/// editor's <c>run_folder.gd</c> reads the same names.
/// </summary>
[GdMirror("res://addons/godot_rl/editor/common/run_folder.gd", Member = "")]
public sealed class RunFolder
{
    public const string Model = "model.rlmodel";
    public const string Best = "best.rlmodel";
    public const string Metrics = "metrics.bin";
    public const string Checkpoints = "checkpoints";
    public const string RunJson = "run.json";
    /// <summary>Run-level state saved once per checkpoint, not per session (shared curriculum drivers, module state).</summary>
    public const string RunState = "checkpoints/run_state.rlckpt";
    public const string ModelExtension = ".rlmodel";
    public const string BestOfStagePrefix = "best_stage_";
    public const string StageCompletePrefix = "stage_";
    public const string StageCompleteSuffix = "_complete";
    public const string CheckpointPrefix = "update_";
    public const string CheckpointExtension = ".rlckpt";

    /// <summary>The keys of run.json's status, beside the sections.</summary>
    public static class StatusKeys
    {
        public const string Status = "status", Updated = "updated", FinishReason = "finish_reason", FinishedBy = "finished_by",
            FinishedByType = "finished_by_type", FinishedDetail = "finished_detail";
    }

    readonly List<IRunJsonSection> _sections = new();

    RunFolder(string path, bool resumed)
    {
        Path = path;
        IsResumed = resumed;
    }

    public string Path { get; }
    /// <summary>Opened with <see cref="Resume"/>: the session loads the newest checkpoint before training starts.</summary>
    public bool IsResumed { get; }

    public static RunFolder Create(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        Directory.CreateDirectory(System.IO.Path.Combine(path, Checkpoints));
        return new RunFolder(path, resumed: false);
    }

    public static RunFolder Resume(string path)
    {
        if (!Directory.Exists(System.IO.Path.Combine(path, Checkpoints)))
            throw new DirectoryNotFoundException($"'{path}' is not a run folder (it has no {Checkpoints}/).");
        return new RunFolder(path, resumed: true);
    }

    public static string BestOfStage(int stage) => BestOfStagePrefix + Number(stage) + ModelExtension;
    public static string StageComplete(int stage) => StageCompletePrefix + Number(stage) + StageCompleteSuffix + ModelExtension;

    /// <summary>The sections run.json holds, in the order they were described.</summary>
    public IReadOnlyList<IRunJsonSection> Sections => _sections;

    /// <summary>
    /// Writes <paramref name="section"/> into run.json from the next write on, under its <see cref="IRunJsonSection.Name"/>.
    /// A second section with a taken name replaces the first.
    /// </summary>
    public void Describe(IRunJsonSection section)
    {
        ArgumentNullException.ThrowIfNull(section);
        int taken = _sections.FindIndex(s => s.Name == section.Name);
        if (taken >= 0) _sections[taken] = section;
        else _sections.Add(section);
    }

    /// <summary>The absolute path of a file in the run (<paramref name="name"/> is one of the names above).</summary>
    public string Of(string name) => System.IO.Path.Combine(Path, name);

    public void WriteModel(string name, ModelFile model)
    {
        ArgumentNullException.ThrowIfNull(model);
        WriteAtomic(name, model.Write);
    }

    /// <summary>
    /// The <see cref="StatusKeys"/> (<c>status</c>, <c>updated</c>, and once finished the reason, by whom and the detail;
    /// statuses and reasons are snake_case enum ids), then one object per described section.
    /// </summary>
    public void WriteRunJson(RunStatus status, FinishReason? finish = null) => WriteAtomic(RunJson, stream =>
    {
        using var json = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });
        json.WriteStartObject();
        json.WriteString(StatusKeys.Status, IdOf(status));
        json.WriteString(StatusKeys.Updated, DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture));
        if (finish is not null)
        {
            json.WriteString(StatusKeys.FinishReason, IdOf(finish.Kind));
            json.WriteString(StatusKeys.FinishedBy, finish.By);
            json.WriteString(StatusKeys.FinishedByType, finish.ByType);
            json.WriteString(StatusKeys.FinishedDetail, finish.Detail);
        }
        foreach (var section in _sections)
        {
            json.WriteStartObject(section.Name);
            section.Write(json);
            json.WriteEndObject();
        }
        json.WriteEndObject();
    });

    /// <summary>The snake_case id of an enum value (<c>StopCondition</c> → <c>stop_condition</c>): the one status mapping.</summary>
    public static string IdOf<T>(T value) where T : struct, Enum
    {
        string name = value.ToString();
        var id = new StringBuilder(name.Length + 4);
        for (int i = 0; i < name.Length; i++)
        {
            if (char.IsUpper(name[i]) && i > 0) id.Append('_');
            id.Append(char.ToLowerInvariant(name[i]));
        }
        return id.ToString();
    }

    static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    void WriteAtomic(string name, Action<Stream> write)
    {
        string path = Of(name);
        string temporary = path + ".tmp";
        using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write)) write(stream);
        File.Move(temporary, path, overwrite: true);
    }
}
