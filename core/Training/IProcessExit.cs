namespace GodotRL.Training;

/// <summary>
/// Capability of a route whose process exits when the run is over for it, with a code of its own (a worker: stopped by
/// the learner, an error, refused; a calibration trial: its result). The launch mode quits with <see cref="ExitCode"/>
/// once it is set, instead of its own pass or fail code.
/// </summary>
public interface IProcessExit
{
    /// <summary>The code the process exits with (<c>WorkerExitCode</c>); null while the run goes on.</summary>
    int? ExitCode { get; }
}
