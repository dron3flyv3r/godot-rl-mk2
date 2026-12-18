using System;

namespace GodotRL.Training;

/// <summary>Runs the update in <see cref="Start"/>, on the caller's thread: it has ended before <see cref="Start"/> returns.</summary>
public sealed class InlineUpdateRunner : IUpdateRunner
{
    UpdateInfo _info;
    Exception? _error;
    bool _done;

    public bool IsRunning => _done;

    public void Start(ITrainer trainer)
    {
        ArgumentNullException.ThrowIfNull(trainer);
        if (_done) throw new InvalidOperationException("The last update was not completed.");
        try
        {
            _info = trainer.Update();
            _error = null;
        }
        catch (Exception e)
        {
            _info = default;
            _error = e;
        }
        _done = true;
    }

    public bool TryComplete(out UpdateInfo info, out Exception? error)
    {
        info = _info;
        error = _error;
        if (!_done) return false;
        _done = false;
        _error = null;
        return true;
    }

    public void Wait() { }

    public void Dispose() { }
}
