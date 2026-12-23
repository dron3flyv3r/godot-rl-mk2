namespace GodotRL.Bridge;

/// <summary>Told of every match that begins, before its agents decide.</summary>
internal interface IMatchListener
{
    /// <summary>Whether a new match may give agents other players, so what they recorded must reach the old ones first.</summary>
    bool ChangesPlayers { get; }

    /// <param name="requests">Holds the match's sides (<see cref="DecisionRequests.PlacesOf"/>, <see cref="DecisionRequests.MembersOf"/>) during the call.</param>
    void MatchBegins(in MatchStart match, DecisionRequests requests);
}
