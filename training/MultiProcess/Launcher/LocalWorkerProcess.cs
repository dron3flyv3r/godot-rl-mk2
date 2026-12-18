using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using GodotRL.Distributed.Launch;

namespace GodotRL.Training.MultiProcess.Launcher;

/// <summary>A worker as an operating-system process on this machine; its output is read on the process's own threads into a queue.</summary>
public sealed class LocalWorkerProcess : IWorkerProcess
{
    readonly Process _process;
    readonly ConcurrentQueue<string> _lines = new();

    public LocalWorkerProcess(int worker, Process process)
    {
        Worker = worker;
        _process = process;
        _process.OutputDataReceived += OnLine;
        _process.ErrorDataReceived += OnLine;
        _process.BeginOutputReadLine();
        _process.BeginErrorReadLine();
    }

    public int Worker { get; }
    public bool IsRunning => !_process.HasExited;
    public int? ExitCode => _process.HasExited ? _process.ExitCode : null;

    public bool TryReadLine(out string line) => _lines.TryDequeue(out line!);

    public void Kill()
    {
        try
        {
            if (!_process.HasExited) _process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
        }
    }

    public void Dispose()
    {
        Kill();
        _process.Dispose();
    }

    void OnLine(object sender, DataReceivedEventArgs e)
    {
        if (e.Data is not null) _lines.Enqueue(e.Data);
    }
}
