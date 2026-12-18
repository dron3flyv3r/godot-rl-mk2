using System;
using Godot;
using GodotRL.Distributed.Status;

namespace GodotRL.Training.MultiProcess;

/// <summary>
/// Pauses the learner's scene while any session's update runs (sessions update independently; the scene resumes when the
/// last one ends) and says so in the status. Main thread only, like the callbacks that hold it.
/// </summary>
public sealed class PreviewPauseGate(Func<SceneTree?> tree, LearnerStatus status)
{
    int _holders;

    public void Hold()
    {
        if (_holders++ == 0) Set(true);
    }

    public void Release()
    {
        if (_holders > 0 && --_holders == 0) Set(false);
    }

    void Set(bool paused)
    {
        if (tree() is { } scene) scene.Paused = paused;
        status.PreviewPaused = paused;
    }
}
