using System;
using System.Collections.Generic;

namespace GodotRL.Training;

/// <summary>
/// Sessions whose agents share an environment. They need each other to learn, so they end together: once every one has
/// reached its budget, or as soon as one ends for any other reason. Schedules follow the slowest, so none stops learning
/// while it still plays for the others.
/// <para>Read and changed on the main thread only. A member ends its partners at their own next safe point
/// (<see cref="TrainingSession.EndWithPartners"/>), never from inside its own end.</para>
/// </summary>
internal sealed class SessionLink
{
    readonly List<TrainingSession> _members = new();
    TrainingSession? _firstEnded;

    /// <summary>
    /// Links two sessions, and everything each was linked to. One that has ended well is left alone; one that failed fails
    /// the other, which would train without its partner.
    /// </summary>
    public static void Join(TrainingSession one, TrainingSession other)
    {
        ArgumentNullException.ThrowIfNull(one);
        ArgumentNullException.ThrowIfNull(other);
        if (ReferenceEquals(one, other) || HasEndedWell(one) || HasEndedWell(other)) return;
        var link = one.Link ?? new SessionLink();
        if (ReferenceEquals(link, other.Link)) return;
        link.Add(one);
        if (other.Link is { } absorbed)
            foreach (var member in absorbed._members) link.Add(member);
        else link.Add(other);
    }

    /// <summary>The steps of the member that has the fewest.</summary>
    public long SlowestSteps
    {
        get
        {
            long slowest = long.MaxValue;
            foreach (var member in _members) slowest = Math.Min(slowest, member.Trainer?.TotalSteps ?? 0);
            return slowest;
        }
    }

    public bool AllReachedBudget
    {
        get
        {
            foreach (var member in _members)
                if (!member.HasReachedBudget) return false;
            return true;
        }
    }

    public void OnEnded(TrainingSession member) => _firstEnded ??= member;

    /// <summary>Why <paramref name="member"/> must end now; null while every partner trains.</summary>
    public FinishReason? EndFor(TrainingSession member)
    {
        if (_firstEnded is not { Finished: { } finished } partner || ReferenceEquals(partner, member)) return null;
        if (finished.Kind == FinishKind.Completed) return finished;
        var kind = finished.Status == RunStatus.Failed ? FinishKind.Failed : finished.Kind;
        return new FinishReason(kind, $"'{partner.Behavior}', which shares its environment, {finished.Describe()}", ByType: nameof(SessionLink))
        {
            TrainerIntact = member.Trainer is { UpdateCount: > 0 },
        };
    }

    void Add(TrainingSession member)
    {
        if (!_members.Contains(member)) _members.Add(member);
        member.Link = this;
        if (member.Finished is not null) OnEnded(member);
    }

    static bool HasEndedWell(TrainingSession session) => session.Finished is { Status: not RunStatus.Failed };
}
