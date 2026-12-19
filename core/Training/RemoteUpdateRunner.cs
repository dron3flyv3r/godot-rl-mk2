using System;

namespace GodotRL.Training;

/// <summary>
/// The runner of a session that never updates in its own process: a worker's (its learner updates) or a calibration
/// trial's (nothing trains). <see cref="IUpdateRunner.UpdatesLocally"/> is false, so the session never starts an update here, whoever asks
/// (<see cref="TrainingSession.UpdateIfReady"/> from a <see cref="TrainingLoop"/>, or <see cref="TrainingSession.UpdateNow"/>).
/// </summary>
public sealed class RemoteUpdateRunner : IUpdateRunner
{
    public bool UpdatesLocally => false;
    public bool IsRunning => false;

    public void Start(ITrainer trainer) =>
        throw new InvalidOperationException("This session's updates run in its learner's process, never here.");

    public bool TryComplete(out UpdateInfo info, out Exception? error)
    {
        info = default;
        error = null;
        return false;
    }

    public void Wait() { }

    public void Dispose() { }
}
