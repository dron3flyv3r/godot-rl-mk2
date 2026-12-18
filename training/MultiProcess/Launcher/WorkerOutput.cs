using Godot;

namespace GodotRL.MultiProcess.Launcher;

/// <summary>
/// Where the lines a worker or calibration trial prints go: the learner's own output (which the editor's Output panel
/// shows), prefixed <c>worker n:</c>. The learner (<c>Learner.WorkerOutput</c>) and the calibration (its trial host) are the
/// only readers of a worker's pipes, and both write here.
/// </summary>
public static class WorkerOutput
{
    public static void Print(int worker, string line) => GD.Print(Line(worker, line));

    public static string Line(int worker, string line) => $"worker {worker}: {line}";
}
