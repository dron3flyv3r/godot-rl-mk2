using System;
using System.Text.Json;
using GodotRL.Discovery;
using GodotRL.Matches;
using GodotRL.Training;
using GodotRL.Training.Session;

namespace GodotRL.SelfPlay;

/// <summary>
/// The run's opponents, written as the <c>self_play</c> section: for each line-up its rating, its saved versions with the folder of
/// their models, and the listed opponents; with how the newest policy of the other side did against each.
/// </summary>
public sealed class RunSelfPlay(LeagueDriver driver, SelfPlayRules rules, MatchTally matches) : TrainingCallback, IRunSection
{
    /// <summary>The keys of the <c>self_play</c> section; a run without self-play has none.</summary>
    [GdMirror("res://addons/godot_rl/runtime/training/sections/rl_run_self_play.gd", Member = "RLKeys")]
    public static class Keys
    {
        public const string Section = "self_play", PoolSize = "pool_size", LineUps = "line_ups", Name = "name", Behaviors = "behaviors",
            Rating = "rating", KeepsVersions = "keeps_versions", StepsToNext = "steps_to_next", Versions = "versions", Opponents = "opponents",
            Id = "id", Step = "step", Folder = "folder", Won = "won", Draw = "draw", Lost = "lost";
    }

    public static readonly RunSectionKey SectionKey = new(Keys.Section);

    public RunSectionKey Key => SectionKey;

    public void Write(Utf8JsonWriter json)
    {
        ArgumentNullException.ThrowIfNull(json);
        json.WriteNumber(Keys.PoolSize, rules.PoolSize);
        json.WriteStartArray(Keys.LineUps);
        for (int i = 0; i < driver.League.Count; i++) WriteLineUp(json, i);
        json.WriteEndArray();
    }

    void WriteLineUp(Utf8JsonWriter json, int index)
    {
        var league = driver.League;
        var lineUp = league.LineUpAt(index);
        json.WriteStartObject();
        json.WriteString(Keys.Name, lineUp.ToString());
        json.WriteStartArray(Keys.Behaviors);
        foreach (string behavior in lineUp.Behaviors) json.WriteStringValue(behavior);
        json.WriteEndArray();
        json.WriteNumber(Keys.Rating, league.LiveRating(index));
        json.WriteBoolean(Keys.KeepsVersions, league.KeepsVersions(index));
        json.WriteNumber(Keys.StepsToNext, driver.StepsToNext(index));
        json.WriteStartArray(Keys.Versions);
        var pool = league.PoolOf(index);
        for (int i = 0; i < pool.Count; i++) WriteVersion(json, index, pool[i]);
        json.WriteEndArray();
        json.WriteStartArray(Keys.Opponents);
        for (int i = 0; i < rules.Opponents.Count; i++)
            if (rules.Opponents[i].CanPlay(lineUp)) WriteOpponent(json, lineUp, i);
        json.WriteEndArray();
        json.WriteEndObject();
    }

    void WriteVersion(Utf8JsonWriter json, int lineUp, PoolEntry entry)
    {
        json.WriteStartObject();
        json.WriteNumber(Keys.Id, entry.Id);
        json.WriteNumber(Keys.Step, entry.Step);
        json.WriteNumber(Keys.Rating, entry.Rating);
        json.WriteString(Keys.Folder, VersionFiles.FolderOf(lineUp, entry.Id));
        WriteResults(json, new Opponent(driver.League.LineUpAt(lineUp).ToString(), Cast.Saved(entry.Id)));
        json.WriteEndObject();
    }

    void WriteOpponent(Utf8JsonWriter json, LineUp lineUp, int index)
    {
        json.WriteStartObject();
        json.WriteString(Keys.Name, rules.Opponents[index].Name);
        json.WriteNumber(Keys.Rating, rules.Opponents[index].Rating);
        json.WriteString(Keys.Folder, rules.Opponents[index].Models is null ? "" : VersionFiles.FolderOfOpponent(index));
        WriteResults(json, new Opponent(lineUp.ToString(), Cast.Fixed(index)));
        json.WriteEndObject();
    }

    void WriteResults(Utf8JsonWriter json, Opponent opponent)
    {
        json.WriteNumber(Keys.Won, matches.Against(opponent, SideResult.Won));
        json.WriteNumber(Keys.Draw, matches.Against(opponent, SideResult.Draw));
        json.WriteNumber(Keys.Lost, matches.Against(opponent, SideResult.Lost));
    }
}
