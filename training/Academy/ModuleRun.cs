namespace GodotRL.Academy;

/// <summary>
/// A module and the setup its <see cref="RLAcademyModule.ConfigureRun"/> got. <see cref="Failed"/>: that call reported
/// an error, so the behaviors it covers do not train (a run without its curriculum would train something else).
/// </summary>
internal sealed record ModuleRun(RLAcademyModule Module, RunSetup Setup)
{
    public bool Failed { get; init; }
}
