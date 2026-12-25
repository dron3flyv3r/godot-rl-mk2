using System;
using System.Globalization;
using System.IO;

namespace GodotRL.Training.Session;

/// <summary>
/// One long-term checkpoint of a run: <c>&lt;run&gt;/checkpoints/long_term/&lt;seconds trained&gt;/</c>, itself laid out as a run
/// folder (the run state, and per behavior its checkpoint and models). So a copy of it is a run that can be resumed, and
/// the run it came from is never written to.
/// </summary>
public static class LongTermFolder
{
    const string UnfinishedSuffix = ".unfinished";

    public static string PathOf(string run, TimeSpan trained) =>
        Path.Combine(run, RunFolder.LongTerm, ((long)trained.TotalSeconds).ToString(CultureInfo.InvariantCulture));

    /// <summary>Where the checkpoint is put together, so one that is cut short is never taken for a whole one.</summary>
    internal static string UnfinishedPathOf(string path) => path + UnfinishedSuffix;

    /// <summary>The run <paramref name="path"/> was saved from; null when it is no long-term checkpoint.</summary>
    public static string? RunOf(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        string full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        if (TrainedAt(full) is null || Path.GetDirectoryName(full) is not { } parent) return null;
        string run = Path.GetFullPath(Path.Combine(parent, "..", ".."));
        return Path.GetFullPath(Path.Combine(run, RunFolder.LongTerm)) == parent ? run : null;
    }

    /// <summary>How long the run had trained; null when the folder's name does not say so.</summary>
    public static TimeSpan? TrainedAt(string path) =>
        long.TryParse(Path.GetFileName(path), NumberStyles.None, CultureInfo.InvariantCulture, out long seconds) ? TimeSpan.FromSeconds(seconds) : null;

    /// <summary>
    /// Copies the checkpoint to a new run folder and returns it. <paramref name="newRun"/> names a folder that does not exist
    /// yet, and is asked again when another run took it meanwhile. The folder appears whole or, when a write fails, not at all.
    /// </summary>
    public static string CopyToNew(string path, Func<string> newRun)
    {
        ArgumentNullException.ThrowIfNull(newRun);
        string unfinished = $"{newRun()}.{Environment.ProcessId}{UnfinishedSuffix}";
        try
        {
            Copy(path, unfinished);
            while (true)
            {
                string run = newRun();
                try
                {
                    Directory.Move(unfinished, run);
                    return run;
                }
                catch (IOException) when (Directory.Exists(run)) { }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            DeleteIfThere(unfinished);
            throw;
        }
    }

    /// <summary>Deletes what checkpoints of <paramref name="run"/> that were cut short, by a crash for example, left behind.</summary>
    internal static void DeleteUnfinished(string run)
    {
        string folder = Path.Combine(run, RunFolder.LongTerm);
        if (!Directory.Exists(folder)) return;
        foreach (string unfinished in Directory.GetDirectories(folder, "*" + UnfinishedSuffix)) Directory.Delete(unfinished, recursive: true);
    }

    static void DeleteIfThere(string folder)
    {
        try
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    static void Copy(string path, string run)
    {
        foreach (string file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
        {
            string target = Path.Combine(run, Path.GetRelativePath(path, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }
}
