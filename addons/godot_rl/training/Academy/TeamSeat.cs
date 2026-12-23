using GodotRL.Teams;

namespace GodotRL.Academy;

/// <summary>One behavior's place on the board that keeps who plays with whom.</summary>
internal sealed record TeamSeat(TeamBoard Board, int Role);
