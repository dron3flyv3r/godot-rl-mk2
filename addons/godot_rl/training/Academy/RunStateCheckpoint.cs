using System;
using System.IO;
using GodotRL.Diagnostics;
using GodotRL.Training;
using GodotRL.Training.Session;

namespace GodotRL.Academy;

/// <summary>
/// Writes the run state to <c>&lt;run&gt;/</c><see cref="RunFolder.RunState"/> whenever a session writes a checkpoint. A write
/// that fails is a warning, once, as for the checkpoint itself (<see cref="TrainingSession.CheckpointNotWritten"/>).
/// </summary>
internal sealed class RunStateCheckpoint(RunState state, string runFolder) : TrainingCallback
{
    bool _reported;

    public override void OnCheckpoint(int update, string path, TrainingContext ctx)
    {
        try
        {
            state.Write(Path.Combine(runFolder, RunFolder.RunState));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            if (_reported) return;
            _reported = true;
            RLLog.Report(new Diagnostic(Severity.Warning, TrainingSession.CheckpointNotWritten, RunFolder.RunState,
                $"The state of the run as a whole could not be written: {e.Message}"));
        }
    }
}
