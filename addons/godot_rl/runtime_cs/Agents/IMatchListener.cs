namespace GodotRL.Bridge;

/// <summary>Told of every match that begins, before its agents decide.</summary>
internal interface IMatchListener
{
    /// <param name="requests">Holds the match's sides (<see cref="DecisionRequests.PlacesOf"/>, <see cref="DecisionRequests.MembersOf"/>) during the call.</param>
    void MatchBegins(in MatchStart match, DecisionRequests requests);
}
