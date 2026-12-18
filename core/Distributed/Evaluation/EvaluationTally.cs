using System;
using GodotRL.Training;

namespace GodotRL.Distributed.Evaluation;

/// <summary>
/// One process's count of an evaluation it plays: the episodes that ended while it evaluated, up to the
/// <see cref="Request"/>'s share. Begun by <see cref="EvaluationRequests.TryBegin"/>, sent by <see cref="EvaluationRequests.Finish"/>.
/// </summary>
public sealed class EvaluationTally
{
    double _rewardSum, _lengthSum;

    internal EvaluationTally(EvaluationRequest request) => Request = request;

    public EvaluationRequest Request { get; }
    public int Episodes { get; private set; }
    public bool IsDone => Episodes >= Request.Episodes;

    /// <summary>Counts one ended episode; true once the share has ended (later episodes are not counted).</summary>
    public bool Add(in EpisodeSummary episode)
    {
        if (IsDone) return true;
        Episodes++;
        _rewardSum += episode.Reward;
        _lengthSum += episode.Length;
        return IsDone;
    }

    public EvaluationReport ToReport() => new(Request.Behavior, Request.PolicyVersion, Episodes, _rewardSum, _lengthSum);
}
