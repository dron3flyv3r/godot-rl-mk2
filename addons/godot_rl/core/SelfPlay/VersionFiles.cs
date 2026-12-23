using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using GodotRL.Models;
using GodotRL.Training.Session;

namespace GodotRL.SelfPlay;

/// <summary>
/// The saved versions of a run as model files, so they can be played and exported while the run trains and after it:
/// <c>&lt;run&gt;/versions/line_up_&lt;n&gt;/version_&lt;id&gt;/&lt;behavior&gt;.rlmodel</c>. A version that left the pool leaves the disk too.
/// </summary>
/// <param name="runFolder">The run's folder, which holds a folder for each behavior.</param>
/// <param name="failed">Told why files could not be written or deleted; the run goes on, and the next <see cref="Sync"/> tries again.</param>
/// <param name="origin">What every model says about its run (<see cref="ModelOrigin"/>), besides its behavior, steps and rating.</param>
public sealed class VersionFiles(string runFolder, IReadOnlyDictionary<string, string> origin, Action<string> failed)
{
    public const string Folder = "versions", VersionPrefix = "version_", OpponentPrefix = "opponent_";

    /// <summary>A version's folder, relative to the run's.</summary>
    public static string FolderOf(int lineUp, int id) => $"{LineUpFolder(lineUp)}/{VersionPrefix}{Number(id)}";

    /// <summary>A listed opponent's folder, relative to the run's.</summary>
    public static string FolderOfOpponent(int index) => $"{Folder}/{OpponentPrefix}{Number(index)}";

    /// <summary>Writes the models of the listed opponents, so they can be played from the run like its versions.</summary>
    public void Write(IReadOnlyList<FixedOpponent> opponents)
    {
        ArgumentNullException.ThrowIfNull(opponents);
        var kept = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < opponents.Count; i++)
        {
            if (opponents[i].Models is not { } models) continue;
            string folder = Path.Combine(runFolder, FolderOfOpponent(i));
            kept.Add(Path.GetFileName(folder));
            Try(() =>
            {
                foreach (var (behavior, model) in models) WriteModel(model, folder, behavior);
            });
        }
        DeleteOthers(Path.Combine(runFolder, Folder), OpponentPrefix, kept);
    }

    /// <summary>Writes the versions that have no files yet and deletes those of versions that are gone.</summary>
    public void Sync(League league)
    {
        ArgumentNullException.ThrowIfNull(league);
        for (int lineUp = 0; lineUp < league.Count; lineUp++)
        {
            var pool = league.PoolOf(lineUp);
            var kept = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < pool.Count; i++)
            {
                string folder = Path.Combine(runFolder, FolderOf(lineUp, pool[i].Id));
                kept.Add(Path.GetFileName(folder));
                if (Directory.Exists(folder)) continue;
                var (saved, entry) = (pool.SavedAt(i), pool[i]);
                Try(() => Write(folder, saved, entry));
            }
            DeleteOthers(Path.Combine(runFolder, LineUpFolder(lineUp)), VersionPrefix, kept);
        }
    }

    /// <summary>Into a temporary folder first, so a version is there whole or not at all.</summary>
    void Write(string folder, SavedLineUp saved, PoolEntry entry)
    {
        string temporary = folder + ".tmp";
        if (Directory.Exists(temporary)) Directory.Delete(temporary, recursive: true);
        Directory.CreateDirectory(temporary);
        for (int i = 0; i < saved.Models.Count; i++)
        {
            string behavior = saved.LineUp.Behaviors[i];
            WriteModel(WithOrigin(saved.Models[i], behavior, entry), temporary, behavior);
        }
        Directory.Move(temporary, folder);
    }

    static void WriteModel(ModelFile model, string folder, string behavior)
    {
        Directory.CreateDirectory(folder);
        model.Write(Path.Combine(folder, behavior + RunFolder.ModelExtension));
    }

    /// <summary>The files are a copy for people: training does not end because the disk refuses them.</summary>
    void Try(Action write)
    {
        try
        {
            write();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            failed(e.Message);
        }
    }

    ModelFile WithOrigin(ModelFile model, string behavior, PoolEntry entry)
    {
        var metadata = new Dictionary<string, string>(origin, StringComparer.Ordinal)
        {
            [ModelOrigin.Behavior] = behavior,
            [ModelOrigin.Steps] = entry.Step.ToString(CultureInfo.InvariantCulture),
            [ModelOrigin.Rating] = entry.Rating.ToString("R", CultureInfo.InvariantCulture),
        };
        return new ModelFile(model.Header with { Metadata = metadata }, model.Weights);
    }

    /// <summary>Only folders this class made: anything else in there is the user's.</summary>
    void DeleteOthers(string folder, string prefix, HashSet<string> kept)
    {
        if (!Directory.Exists(folder)) return;
        foreach (string version in Directory.GetDirectories(folder, prefix + "*"))
            if (!kept.Contains(Path.GetFileName(version)) && IsNumbered(Path.GetFileName(version), prefix)) Try(() => Directory.Delete(version, recursive: true));
    }

    static bool IsNumbered(string name, string prefix) => int.TryParse(name.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out _);
    static string LineUpFolder(int lineUp) => $"{Folder}/line_up_{Number(lineUp)}";
    static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}
