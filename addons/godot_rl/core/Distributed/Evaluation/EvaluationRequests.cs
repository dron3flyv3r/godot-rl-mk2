using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Evaluation;

/// <summary>
/// Where the scene runs (a worker, or one process): the evaluations the learner asked this process for, oldest first.
/// At a version boundary, once the requested version's weights are loaded, the host begins one (<see cref="TryBegin"/>),
/// plays its episodes with the policy frozen and nothing recorded, adds each ended episode to the tally, and
/// <see cref="Finish"/>es it, which reports to the learner. Its behavior collects nothing meanwhile: alone, the
/// round waits for it; beside others, a round they end gets no steps from it.
/// </summary>
public sealed class EvaluationRequests : IDisposable
{
    readonly ModuleRouter _router;
    readonly List<EvaluationRequest> _waiting = new();
    readonly WireBuffer _buffer = new();
    readonly IDisposable _subscription;
    readonly HashSet<BehaviorHandle> _playing = new();

    public EvaluationRequests(ModuleRouter router)
    {
        ArgumentNullException.ThrowIfNull(router);
        if (router.Role == ProcessRole.Learner)
            throw new ArgumentException("A learner asks for evaluations (EvaluationOnWorkers); it plays none itself.", nameof(router));
        _router = router;
        _subscription = router.On(EvaluationChannels.Requests, message => _waiting.Add(EvaluationRequest.Read(message.Payload)));
    }

    /// <summary>How many evaluations this process has begun.</summary>
    public long Begun { get; private set; }
    /// <summary>Whether one is being played.</summary>
    public bool IsPlaying => _playing.Count > 0;

    /// <summary>Whether any evaluation waits to be played (a sink's cheap check before it looks for its own).</summary>
    public bool AnyWaiting => _waiting.Count > 0;

    /// <summary>Whether an evaluation of <paramref name="behavior"/> waits to be played.</summary>
    public bool HasWaiting(BehaviorHandle behavior)
    {
        foreach (var request in _waiting)
            if (request.Behavior == behavior) return true;
        return false;
    }

    /// <summary>
    /// Begins the oldest waiting evaluation of <paramref name="behavior"/> whose weights are loaded (its version at most
    /// <paramref name="loadedVersion"/>); false when none is ready.
    /// </summary>
    public bool TryBegin(BehaviorHandle behavior, int loadedVersion, [NotNullWhen(true)] out EvaluationTally? tally)
    {
        for (int i = 0; i < _waiting.Count; i++)
        {
            var request = _waiting[i];
            if (request.Behavior != behavior || request.PolicyVersion > loadedVersion) continue;
            _waiting.RemoveAt(i);
            tally = new EvaluationTally(request);
            Begun++;
            _playing.Add(behavior);
            return true;
        }
        tally = null;
        return false;
    }

    /// <summary>Reports the tally to the learner (in one process, back to this process's own evaluation).</summary>
    public void Finish(EvaluationTally tally)
    {
        ArgumentNullException.ThrowIfNull(tally);
        _playing.Remove(tally.Request.Behavior);
        _buffer.Clear();
        tally.ToReport().Write(_buffer);
        _router.Send(EvaluationChannels.Reports, _buffer.Written);
    }

    /// <summary>The behavior ended, so what it was evaluating is not finished.</summary>
    public void Ended(BehaviorHandle behavior) => _playing.Remove(behavior);

    public void Dispose() => _subscription.Dispose();
}
