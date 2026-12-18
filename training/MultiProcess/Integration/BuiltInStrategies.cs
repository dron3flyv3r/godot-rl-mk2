using System;
using GodotRL.Distributed.Sync;

namespace GodotRL.Training.MultiProcess.Integration;

/// <summary>
/// INTEGRATION POINT (stage 3): the core's two built-in sync strategies (<c>SynchronousRollouts</c>, <c>StreamedSteps</c>,
/// built with the learner). <c>RLSyncRollouts</c> and <c>RLStreamSteps</c> build theirs only through here.
/// </summary>
internal static class BuiltInStrategies
{
    public static SyncStrategy Rollouts(int policyLag) =>
        throw new NotImplementedException($"Stage 3: return new SynchronousRollouts({policyLag}).");

    public static SyncStrategy Streamed(int maxPolicyLag, int fragmentSteps) =>
        throw new NotImplementedException($"Stage 3: return new StreamedSteps({maxPolicyLag}, {fragmentSteps}).");
}
