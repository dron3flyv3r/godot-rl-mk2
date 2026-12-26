using System;
using System.Globalization;
using System.IO;
using System.Text.Json;
using GodotRL.Config;
using GodotRL.Diagnostics;

namespace GodotRL.Training.Session;

/// <summary>What a run's <c>run.json</c> says about the run, read back: the C# side of the editor's <c>run_folder.gd</c>.</summary>
public sealed record RunRecord(string Name, string Behavior, RunStatus Status, DateTime Updated)
{
    public static readonly DiagnosticCode Unreadable = new("run.unreadable", Severity.Error,
        "A run's run.json is missing or cannot be read.",
        "Pick another run; a run folder without a whole run.json is damaged or is no run.");

    /// <summary>Why the run ended; null while it trains.</summary>
    public FinishReason? Finish { get; init; }
    /// <summary>The settings it trains with; null for an algorithm this build does not know.</summary>
    public AlgorithmConfig? Algorithm { get; init; }
    /// <summary>How many continuous values its agents choose; null for a run that does not say.</summary>
    public int? ContinuousActions { get; init; }

    /// <summary>Training at <paramref name="now"/> (UTC): it says so and did not go silent.</summary>
    public bool IsLiveAt(DateTime now) => Status == RunStatus.Running && RunLiveness.IsFresh(Updated, now);

    public static bool ExistsIn(string folder) => File.Exists(Path.Combine(folder, RunFolder.RunJson));

    /// <summary>Null, with the reason in <paramref name="diagnostics"/>, when there is no readable run.json in <paramref name="folder"/>.</summary>
    public static RunRecord? Read(string folder, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(diagnostics);
        string path = Path.Combine(folder, RunFolder.RunJson);
        try
        {
            using var json = JsonDocument.Parse(File.ReadAllBytes(path));
            if (json.RootElement.ValueKind == JsonValueKind.Object) return Of(json.RootElement, folder);
            diagnostics.Error(Unreadable, path, "The file holds no JSON object.");
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            diagnostics.Error(Unreadable, path, e.Message);
        }
        return null;
    }

    static RunRecord Of(JsonElement json, string folder)
    {
        string full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        var run = json.TryGetProperty(RunDescription.Section, out var section) ? section : default;
        return new RunRecord(
            TextOf(run, RunDescription.Keys.Name) ?? Path.GetFileName(Path.GetDirectoryName(full)) ?? "",
            TextOf(run, RunDescription.Keys.Behavior) ?? Path.GetFileName(full),
            RunFolder.FromId<RunStatus>(TextOf(json, RunFolder.StatusKeys.Status)) ?? RunStatus.Running,
            UpdatedOf(TextOf(json, RunFolder.StatusKeys.Updated)))
        {
            Finish = FinishOf(json),
            Algorithm = RunDescription.AlgorithmIn(run),
            ContinuousActions = RunShape.ContinuousActionsIn(json),
        };
    }

    /// <summary>Null for a value that is absent, empty or no text.</summary>
    static string? TextOf(JsonElement json, string key) =>
        json.ValueKind == JsonValueKind.Object && json.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String
        && value.GetString() is { Length: > 0 } text ? text : null;

    static FinishReason? FinishOf(JsonElement json) =>
        RunFolder.FromId<FinishKind>(TextOf(json, RunFolder.StatusKeys.FinishReason)) is { } kind
            ? new FinishReason(kind, TextOf(json, RunFolder.StatusKeys.FinishedDetail) ?? "", TextOf(json, RunFolder.StatusKeys.FinishedBy), TextOf(json, RunFolder.StatusKeys.FinishedByType))
            : null;

    /// <summary>The beginning of time for a run that does not say: silent, so not live.</summary>
    static DateTime UpdatedOf(string? text) =>
        DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var updated)
            ? updated : DateTime.MinValue;
}
