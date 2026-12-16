using System.Collections.Generic;
using Godot;
using GodotRL.Bridge;
using GodotRL.Diagnostics;
using GodotRL.Training.Session;
using SessionKeys = GodotRL.Bridge.RLContract.SessionStatusKeys;
using GdDictionary = Godot.Collections.Dictionary;

namespace GodotRL.Academy;

/// <summary>
/// The one writer of the status dictionaries GDScript reads (<see cref="RLContract.AcademyStatus"/>): every key comes from
/// the contract, and a value that is unknown is left out rather than given a stand-in.
/// </summary>
internal static class StatusWriter
{
    public static GdDictionary Academy(LaunchSettings launch, int ticks, bool finished, float timeScale, string? runFolder,
        IEnumerable<SessionView> sessions, DiagnosticList diagnostics)
    {
        var sessionList = new Godot.Collections.Array();
        foreach (var view in sessions) sessionList.Add(Session(view));
        var problems = new Godot.Collections.Array();
        foreach (var diagnostic in diagnostics.All) problems.Add(Diagnostic(diagnostic));
        var status = new GdDictionary
        {
            [RLContract.AcademyStatusKeys.Mode] = (int)launch.Mode,
            [RLContract.AcademyStatusKeys.Ticks] = ticks,
            [RLContract.AcademyStatusKeys.Finished] = finished,
            [RLContract.AcademyStatusKeys.TimeScale] = timeScale,
            [RLContract.AcademyStatusKeys.Sessions] = sessionList,
            [RLContract.AcademyStatusKeys.Diagnostics] = problems,
        };
        if (launch.IsPreflight) status[RLContract.AcademyStatusKeys.PreflightTicks] = launch.PreflightTicks;
        if (runFolder is not null) status[RLContract.AcademyStatusKeys.RunFolder] = runFolder;
        return status;
    }

    public static GdDictionary Session(SessionView view)
    {
        var (session, progress, description, observationSize, actionBranches) = view;
        var status = new GdDictionary
        {
            [SessionKeys.Behavior] = description.Behavior,
            [SessionKeys.State] = (int)session.State,
            [SessionKeys.Steps] = progress.Steps,
            [SessionKeys.Updates] = progress.Updates,
            [SessionKeys.Episodes] = progress.Episodes,
            [SessionKeys.ElapsedSeconds] = progress.Elapsed.TotalSeconds,
            [SessionKeys.BestStep] = progress.BestStep,
            [SessionKeys.ObservationSize] = observationSize,
            [SessionKeys.ActionBranches] = actionBranches,
        };
        if (progress.Budget is { } budget) status[SessionKeys.Budget] = budget;
        if (progress.StepsPerSecond is { } speed) status[SessionKeys.StepsPerSecond] = speed;
        if (progress.Reward is { } reward) status[SessionKeys.Reward] = reward;
        if (progress.Best is { } best) status[SessionKeys.BestReward] = best.Reward;
        if (progress.Lessons > 0 && !progress.Lesson.IsNone)
        {
            status[SessionKeys.Lesson] = progress.Lesson.Index;
            status[SessionKeys.Lessons] = progress.Lessons;
        }
        if (session.Options.Folder is { } folder) status[SessionKeys.Folder] = folder.Path;
        if (session.Finished is { } finish)
        {
            status[SessionKeys.Finish] = (int)finish.Kind;
            status[SessionKeys.FinishDetail] = finish.Describe();
        }
        if (description.Algorithm is { } algorithm) status[SessionKeys.Algorithm] = Discovery.AlgorithmKind.For(algorithm).Label;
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
