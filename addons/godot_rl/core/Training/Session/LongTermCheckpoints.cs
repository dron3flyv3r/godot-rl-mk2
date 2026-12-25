using System;
using System.Collections.Generic;
using System.IO;

namespace GodotRL.Training.Session;

/// <summary>
/// Puts together the long-term checkpoints of one run (<see cref="LongTermFolder"/>), which are never deleted. Its behaviors
/// update at different moments, so a checkpoint is begun by the first and is whole once each has added its part; the run
/// state (<paramref name="writeRunState"/>, given the path) closes it.
/// </summary>
public sealed class LongTermCheckpoints(string run, Action<string> writeRunState)
{
    readonly Dictionary<string, RunFolder> _training = new();
    readonly Dictionary<string, RunFolder> _ended = new();
    readonly HashSet<string> _owing = new();
    string? _path;

    /// <summary>The behavior trains, for the first time or again.</summary>
    public void Join(string behavior, RunFolder folder)
    {
        _ended.Remove(behavior);
        _training[behavior] = folder;
    }

    /// <summary>The checkpoint being put together still needs this behavior's part.</summary>
    public bool Needs(string behavior) => _owing.Contains(behavior);

    /// <summary>Begins the checkpoint of <paramref name="trained"/>, unless one is not whole yet or this one exists.</summary>
    public void Begin(TimeSpan trained)
    {
        string path = LongTermFolder.PathOf(run, trained);
        if (_path is not null || Directory.Exists(path)) return;
        string unfinished = LongTermFolder.UnfinishedPathOf(path);
        if (Directory.Exists(unfinished)) Directory.Delete(unfinished, recursive: true);
        Directory.CreateDirectory(unfinished);
        _path = path;
        _owing.UnionWith(_training.Keys);
        foreach (var (behavior, folder) in _ended) AddLastOf(behavior, folder);
    }

    /// <summary>Adds a behavior's part: its models as they are, and the checkpoint <paramref name="write"/> writes at the path it gets.</summary>
    public void Add(string behavior, int update, Action<string> write)
    {
        CopyModels(_training[behavior], behavior);
        write(Path.Combine(CheckpointsOf(behavior), CheckpointWriter.NameOf(update)));
        Received(behavior);
    }

    /// <summary>The behavior trains no more: from now on its last checkpoint stands for it.</summary>
    public void Leave(string behavior)
    {
        if (!_training.Remove(behavior, out var folder)) return;
        _ended[behavior] = folder;
        if (!Needs(behavior)) return;
        AddLastOf(behavior, folder);
        Received(behavior);
    }

    /// <summary>Gives up the checkpoint being put together.</summary>
    public void Abandon()
    {
        _owing.Clear();
        if (_path is not { } path) return;
        _path = null;
        string unfinished = LongTermFolder.UnfinishedPathOf(path);
        if (Directory.Exists(unfinished)) Directory.Delete(unfinished, recursive: true);
    }

    void Received(string behavior)
    {
        _owing.Remove(behavior);
        if (_owing.Count > 0 || _path is not { } path) return;
        string unfinished = LongTermFolder.UnfinishedPathOf(path);
        writeRunState(Path.Combine(unfinished, RunFolder.RunState));
        Directory.Move(unfinished, path);
        _path = null;
    }

    void AddLastOf(string behavior, RunFolder folder)
    {
        if (CheckpointWriter.SavedIn(folder) is not [.., var newest]) return;
        CopyModels(folder, behavior);
        File.Copy(newest.Path, Path.Combine(CheckpointsOf(behavior), Path.GetFileName(newest.Path)));
    }

    void CopyModels(RunFolder from, string behavior)
    {
        string to = FolderOf(behavior);
        foreach (string model in Directory.EnumerateFiles(from.Path, "*" + RunFolder.ModelExtension))
            File.Copy(model, Path.Combine(to, Path.GetFileName(model)));
    }

    string CheckpointsOf(string behavior) => Directory.CreateDirectory(Path.Combine(FolderOf(behavior), RunFolder.Checkpoints)).FullName;

    string FolderOf(string behavior) => Directory.CreateDirectory(Path.Combine(LongTermFolder.UnfinishedPathOf(_path!), behavior)).FullName;
}
