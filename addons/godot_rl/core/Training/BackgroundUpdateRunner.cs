using System;
using System.Threading;
using System.Threading.Tasks;
using GodotRL.Devices;

namespace GodotRL.Training;

/// <summary>
/// Runs the update on a thread of its own, so the caller's thread (a learner's main thread) keeps polling workers and
/// ticking its preview while it runs. The update runs on the device that was current where it was started. The session
/// completes it at a later poll (<see cref="TryComplete"/>), so callbacks and files stay on the main thread, and waits
/// for it before the trainer is read or freed (<see cref="Wait"/>). Nothing else may touch the trainer meanwhile.
/// </summary>
public sealed class BackgroundUpdateRunner : IUpdateRunner
{
    Task<(UpdateInfo Info, Exception? Error)>? _running;
    bool _disposed;

    public bool IsRunning => _running is not null;
    public bool HasEnded => _running is { IsCompleted: true };

    public void Start(ITrainer trainer)
    {
        ArgumentNullException.ThrowIfNull(trainer);
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_running is not null) throw new InvalidOperationException("The last update was not completed.");
        var device = Device.Current;
        _running = Task.Factory.StartNew(() => Run(trainer, device), CancellationToken.None,
            TaskCreationOptions.LongRunning | TaskCreationOptions.DenyChildAttach, TaskScheduler.Default);
    }

    public bool TryComplete(out UpdateInfo info, out Exception? error)
    {
        info = default;
        error = null;
        if (_running is not { IsCompleted: true } done) return false;
        (info, error) = done.Result;
        _running = null;
        return true;
    }

    public void Wait() => _running?.Wait();

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Wait();
    }

    static (UpdateInfo, Exception?) Run(ITrainer trainer, Device device)
    {
        using var scope = device.Use();
        try
        {
            return (trainer.Update(), null);
        }
        catch (Exception e)
        {
            return (default, e);
        }
    }
}
