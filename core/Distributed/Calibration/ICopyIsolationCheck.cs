namespace GodotRL.Distributed.Calibration;

/// <summary>
/// Seam: checks that the game copies of a calibration worker do not influence each other (bodies of two copies colliding,
/// a shared script variable). Run once by a trial worker that runs more than one copy. When copies leak, a layout never
/// has more than one copy per worker. The thing that makes the copies (<c>RLEnvReplicator</c>) implements it.
/// </summary>
public interface ICopyIsolationCheck
{
    IsolationVerdict Check();
}
