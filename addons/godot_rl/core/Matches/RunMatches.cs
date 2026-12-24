using System;
using System.Text.Json;
using GodotRL.Discovery;
using GodotRL.SelfPlay;
using GodotRL.Training;
using GodotRL.Training.Session;

namespace GodotRL.Matches;

/// <summary>
/// The run's matches, written as the <c>matches</c> section: how many there were, their length, and how the newest policy of
/// each side did. Every behavior of the run writes all sides, because one side's results mean little without the other's.
/// </summary>
public sealed class RunMatches(MatchTally tally) : TrainingCallback, IRunSection
{
    /// <summary>The keys of the <c>matches</c> section; it is empty before the first match ended.</summary>
    [GdMirror("res://addons/godot_rl/runtime/training/sections/rl_run_matches.gd", Member = "RLKeys")]
    public static class Keys
    {
        public const string Section = "matches", Count = "count", MeanSeconds = "mean_seconds", Sides = "sides", Name = "name",
            Won = "won", Draw = "draw", Lost = "lost", Against = "against", Kind = "kind";
    }

    public static readonly RunSectionKey SectionKey = new(Keys.Section);

    public RunSectionKey Key => SectionKey;

    public void Write(Utf8JsonWriter json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (tally.Count == 0) return;
        json.WriteNumber(Keys.Count, tally.Count);
        if (tally.MeanSeconds is { } seconds) json.WriteNumber(Keys.MeanSeconds, seconds);
        json.WriteStartArray(Keys.Sides);
        foreach (string name in tally.Sides) WriteSide(json, name, tally.Of(name)!);
        json.WriteEndArray();
    }

    static void WriteSide(Utf8JsonWriter json, string name, SideTally side)
    {
        json.WriteStartObject();
        json.WriteString(Keys.Name, name);
        WriteResults(json, side.Matches);
        json.WriteStartArray(Keys.Against);
        foreach (var kind in Enum.GetValues<CastKind>())
        {
            if (side.Against(kind) is not { } results) continue;
            json.WriteStartObject();
            json.WriteString(Keys.Kind, RunFolder.IdOf(kind));
            WriteResults(json, results);
            json.WriteEndObject();
        }
        json.WriteEndArray();
        json.WriteEndObject();
    }

    static void WriteResults(Utf8JsonWriter json, ResultWindow results)
    {
        json.WriteNumber(Keys.Won, results.Of(SideResult.Won));
        json.WriteNumber(Keys.Draw, results.Of(SideResult.Draw));
        json.WriteNumber(Keys.Lost, results.Of(SideResult.Lost));
    }
}
