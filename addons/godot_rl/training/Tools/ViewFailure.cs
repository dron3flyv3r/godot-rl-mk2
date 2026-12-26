using System;
using System.Diagnostics;
using System.Linq;

namespace GodotRL.Tools;

/// <summary>What an own view's code did wrong, as the page says it: which view, the error, and the file and line in it.</summary>
static class ViewFailure
{
    /// <summary>The view's constructor, Build or Update threw.</summary>
    public static ToolFailure Threw(Exception exception, Type view) =>
        Named(ToolFailure.Of(exception, view, view.Name, OwnViewCodes.Threw), $"{view.Name} stopped with an error");

    /// <summary>A call of its page threw, seen from inside that call: the view's own line is further up the stack than the exception knows.</summary>
    public static ToolFailure CallFailed(Exception exception, Type view) =>
        Named(ToolFailure.Of(exception, view, view.Name, OwnViewCodes.CallFailed, new StackTrace(fNeedFileInfo: true)), $"{view.Name} asked its page for something it cannot do");

    static ToolFailure Named(ToolFailure failure, string said) =>
        failure with { Problems = [.. failure.Problems.Select(problem => problem with { Message = $"{said}: {problem.Message}" })] };
}
