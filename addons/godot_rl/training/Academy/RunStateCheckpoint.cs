using System.IO;
using GodotRL.Training;
using GodotRL.Training.Session;

namespace GodotRL.Academy;

/// <summary>Writes the run state to <c>&lt;run&gt;/</c><see cref="RunFolder.RunState"/> whenever a session writes a checkpoint.</summary>
internal sealed class RunStateCheckpoint(RunState state, string runFolder) : TrainingCallback
{
    public override void OnCheckpoint(int update, string path, TrainingContext ctx) =>
        state.Write(Path.Combine(runFolder, RunFolder.RunState));
}
