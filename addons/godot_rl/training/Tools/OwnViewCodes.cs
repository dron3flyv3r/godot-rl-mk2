using GodotRL.Diagnostics;

namespace GodotRL.Tools;

/// <summary>What is wrong with an <see cref="RLToolView{TTool}"/> or <see cref="RLResultView{TResult}"/>. The tool still works, on the normal page.</summary>
public static class OwnViewCodes
{
    public static readonly DiagnosticCode TwoViews = new("tool.two_views", Severity.Error,
        "Two views are made for the same tool or result, so neither is used.",
        "Keep one of them and remove the other (or make it abstract), then build.");
    public static readonly DiagnosticCode NotPublic = new("tool.view_not_public", Severity.Error,
        "A tool's own view is not public, so it is not used.",
        "Write 'public' before the class, and before the class it is inside of if there is one, then build.");
    public static readonly DiagnosticCode NoConstructor = new("tool.view_no_constructor", Severity.Error,
        "A tool's own view has no public constructor without parameters, so it cannot be created.",
        "Remove the constructor's parameters: a view gets what it needs in Build, then build.");
    public static readonly DiagnosticCode Threw = new("tool.view_threw", Severity.Error,
        "A tool's own view stopped with an error, so the normal page is shown; the message holds the error, with the file and line when they are known.",
        "Fix the error in the view's code and build.");
    public static readonly DiagnosticCode CallFailed = new("tool.view_call_failed", Severity.Error,
        "A tool's own view asked its page for something it cannot do, such as setting an option to a value of another type; the message holds the error, with the file and line when they are known.",
        "Fix the call in the view's code and build.");
    public static readonly DiagnosticCode NoResultView = new("tool.no_result_view", Severity.Warning,
        "A tool showed a result of its own type that has no view, so only the type's name is shown.",
        "Write a public class that derives from RLResultView of that type, or show a built-in result, then build.");
}
