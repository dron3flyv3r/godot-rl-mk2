using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using GodotRL.Models;
using GodotRL.State;

namespace GodotRL.Training.Session;

/// <summary>
/// Writes the session's state tree through <see cref="CheckpointFile"/> as <c>checkpoints/update_&lt;n&gt;.rlckpt</c>;
/// prunes to <see cref="Keep"/> files (fewer than 1: keeps all); resumes from the newest one.
/// </summary>
public sealed class CheckpointWriter(RunFolder folder, StateTree state, int keep)
{
    public static readonly Diagnostics.DiagnosticCode NothingToResume = new("checkpoint.none", Diagnostics.Severity.Error,
        "The run has no checkpoint to resume from.",
        "Resume a run that saved a checkpoint, or start a new run with Train.");
    const string Prefix = RunFolder.CheckpointPrefix;
    const string Extension = RunFolder.CheckpointExtension;

    public RunFolder Folder { get; } = folder;
    public StateTree State { get; } = state;
    public int Keep { get; } = keep;

    public static string NameOf(int update) => Prefix + update.ToString(CultureInfo.InvariantCulture) + Extension;

    public string Write(int update, PolicySignature signature)
    {
        string path = System.IO.Path.Combine(Folder.Path, RunFolder.Checkpoints, NameOf(update));
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        CheckpointFile.Write(path, State, signature);
        Prune();
        return path;
    }

    /// <summary>Loads the newest checkpoint, through <paramref name="migration"/> when one is given (a network's renames).</summary>
    public bool TryResume(PolicySignature signature, Diagnostics.DiagnosticList diagnostics, IStateMigration? migration = null)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        var saved = Saved();
        if (saved.Count == 0)
        {
            diagnostics.Error(NothingToResume, Folder.Path, "The run has no checkpoint to resume from.");
            return false;
        }
        var found = CheckpointFile.Read(saved[^1].Path, State, signature, migration);
        diagnostics.AddRange(found);
        return !found.HasErrors;
    }

    /// <summary>The checkpoint files, oldest first.</summary>
    public IReadOnlyList<(int Update, string Path)> Saved() => SavedIn(Folder);

    /// <summary>The checkpoint files of <paramref name="run"/>, oldest first.</summary>
    public static IReadOnlyList<(int Update, string Path)> SavedIn(RunFolder run)
    {
        ArgumentNullException.ThrowIfNull(run);
        var saved = new List<(int, string)>();
        string folder = System.IO.Path.Combine(run.Path, RunFolder.Checkpoints);
        if (!Directory.Exists(folder)) return saved;
        foreach (var path in Directory.GetFiles(folder, Prefix + "*" + Extension))
        {
            string number = System.IO.Path.GetFileNameWithoutExtension(path)[Prefix.Length..];
            if (int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out int update)) saved.Add((update, path));
        }
        saved.Sort((a, b) => a.Item1.CompareTo(b.Item1));
        return saved;
    }

    void Prune()
    {
        if (Keep < 1) return;
        var saved = Saved();
        for (int i = 0; i < saved.Count - Keep; i++) File.Delete(saved[i].Path);
    }
}
