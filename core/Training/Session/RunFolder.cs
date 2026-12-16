using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using GodotRL.Models;

namespace GodotRL.Training.Session;

/// <summary>
/// A run's folder layout: <c>model.rlmodel</c>, <c>best.rlmodel</c>, <c>best_stage_&lt;n&gt;.rlmodel</c>,
/// <c>stage_&lt;n&gt;_complete.rlmodel</c>, <c>metrics.bin</c>, <c>checkpoints/</c>, <c>run.json</c>. Atomic writes.
/// </summary>
public sealed class RunFolder
{
    public const string Model = "model.rlmodel";
    public const string Best = "best.rlmodel";
    public const string Metrics = "metrics.bin";
    public const string Checkpoints = "checkpoints";
    public const string RunJson = "run.json";
    /// <summary>Run-level state saved once per checkpoint, not per session (shared curriculum drivers, module state).</summary>
    public const string RunState = "checkpoints/run_state.rlckpt";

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

    public static string BestOfStage(int stage) => $"best_stage_{stage}.rlmodel";
    public static string StageComplete(int stage) => $"stage_{stage}_complete.rlmodel";

    /// <summary>The absolute path of a file in the run (<paramref name="name"/> is one of the names above).</summary>
    public string Of(string name) => System.IO.Path.Combine(Path, name);

    public void WriteModel(string name, ModelFile model)
    {
        ArgumentNullException.ThrowIfNull(model);
        WriteAtomic(name, model.Write);
    }

    /// <summary>
    /// <c>{"status", "updated"}</c>, and once finished <c>"finish_reason"</c>, <c>"finished_by"</c>,
    /// <c>"finished_by_type"</c>, <c>"finished_detail"</c>. Statuses and reasons are snake_case enum ids.
    /// </summary>
    public void WriteRunJson(RunStatus status, FinishReason? finish = null) => WriteAtomic(RunJson, stream =>
    {
        using var json = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });
        json.WriteStartObject();
        json.WriteString("status", IdOf(status));
        json.WriteString("updated", DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture));
        if (finish is not null)
        {
            json.WriteString("finish_reason", IdOf(finish.Kind));
            json.WriteString("finished_by", finish.By);
            json.WriteString("finished_by_type", finish.ByType);
            json.WriteString("finished_detail", finish.Detail);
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

    void WriteAtomic(string name, Action<Stream> write)
    {
        string path = Of(name);
        string temporary = path + ".tmp";
        using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write)) write(stream);
        File.Move(temporary, path, overwrite: true);
    }
}
