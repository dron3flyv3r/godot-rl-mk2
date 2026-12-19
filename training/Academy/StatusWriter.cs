using System.Collections.Generic;
using Godot;
using GodotRL.Bridge;
using GodotRL.Diagnostics;
using GodotRL.Training;
using SessionKeys = GodotRL.Bridge.RLContract.SessionStatusKeys;
using GdDictionary = Godot.Collections.Dictionary;

namespace GodotRL.Academy;

/// <summary>
/// The one writer of the status dictionaries GDScript reads (<see cref="RLContract.AcademyStatus"/>): every key comes from
/// the contract, and a value that is unknown is left out rather than given a stand-in. A session's figures are its run
/// sections (<see cref="TrainingSession.Sections"/>), the same objects run.json holds.
/// </summary>
internal static class StatusWriter
{
    public static GdDictionary Academy(LaunchSettings launch, int ticks, bool finished, float timeScale, string? runFolder,
        IEnumerable<TrainingSession> sessions, DiagnosticList diagnostics, int? exitCode = null)
    {
        var sessionList = new Godot.Collections.Array();
        foreach (var session in sessions) sessionList.Add(Session(session));
        var problems = new Godot.Collections.Array();
        foreach (var diagnostic in diagnostics.All) problems.Add(Diagnostic(diagnostic));
        var status = new GdDictionary
        {
            [RLContract.AcademyStatusKeys.Mode] = launch.Mode,
            [RLContract.AcademyStatusKeys.Ticks] = ticks,
            [RLContract.AcademyStatusKeys.Finished] = finished,
            [RLContract.AcademyStatusKeys.TimeScale] = timeScale,
            [RLContract.AcademyStatusKeys.Sessions] = sessionList,
            [RLContract.AcademyStatusKeys.Diagnostics] = problems,
        };
        if (launch.CheckTicks is { } checkTicks) status[RLContract.AcademyStatusKeys.PreflightTicks] = checkTicks;
        if (runFolder is not null) status[RLContract.AcademyStatusKeys.RunFolder] = runFolder;
        if (exitCode is { } code) status[RLContract.AcademyStatusKeys.ExitCode] = code;
        return status;
    }

    public static GdDictionary Session(TrainingSession session)
    {
        var status = new GdDictionary
        {
            [SessionKeys.Behavior] = session.Behavior,
            [SessionKeys.State] = (int)session.State,
            [SessionKeys.Sections] = Json.ParseString(session.Sections.ToJson()),
        };
        if (session.Options.Folder is { } folder) status[SessionKeys.Folder] = folder.Path;
        if (session.Finished is { } finish)
        {
            status[SessionKeys.Finish] = (int)finish.Kind;
            status[SessionKeys.FinishDetail] = finish.Describe();
        }
        return status;
    }

    public static GdDictionary Diagnostic(Diagnostic diagnostic) => new()
    {
        [RLContract.DiagnosticKeys.Severity] = (int)diagnostic.Severity,
        [RLContract.DiagnosticKeys.Code] = diagnostic.Code.Name,
        [RLContract.DiagnosticKeys.Path] = diagnostic.Path,
        [RLContract.DiagnosticKeys.Message] = diagnostic.Message,
    };
}
