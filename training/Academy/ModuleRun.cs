namespace GodotRL.Academy;

/// <summary>
/// A module and the setup its <see cref="RLAcademyModule.ConfigureRun"/> got. <see cref="Failed"/>: that call reported
/// an error, so the behaviors it covers do not train (a run without its curriculum would train something else).
/// <see cref="JoinsSessions"/>: its session parts (callback, step transform, curriculum, ranking, evaluation) go into this
/// process's sessions; false where only its scene side runs (<see cref="Distributed.ModulePresence.SceneSide"/>).
/// </summary>
internal sealed record ModuleRun(RLAcademyModule Module, RunSetup Setup)
{
    public bool Failed { get; init; }
    public bool JoinsSessions { get; init; } = true;
}
