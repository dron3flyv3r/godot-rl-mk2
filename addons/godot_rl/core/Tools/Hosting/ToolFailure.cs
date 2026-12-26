using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using GodotRL.Diagnostics;

namespace GodotRL.Tools;

/// <summary>An exception as the user reads it: its message and, when the tool's own code is on its stack, the file and line there.</summary>
sealed record ToolFailure(string Reason, IReadOnlyList<Diagnostic> Problems)
{
    public static ToolFailure Of(Exception exception, RLToolKind kind)
    {
        if (exception is DiagnosticException { Diagnostics: { HasErrors: true } diagnostics })
            return new(diagnostics.All.First(d => d.Severity == Severity.Error).Message, diagnostics.All);
        var place = PlaceIn(exception, kind.ToolType);
        string message = MessageOf(exception);
        string reason = place is var (file, line) ? $"{message} ({Path.GetFileName(file)}:{line})" : message;
        string path = place is var (fullFile, fullLine) ? $"{fullFile}:{fullLine}" : kind.Id;
        return new(reason, [new Diagnostic(Severity.Error, ToolSessionCodes.Threw, path, message)]);
    }

    public static DiagnosticException WhileLoading(string input, Exception exception) =>
        exception as DiagnosticException ?? DiagnosticException.Of(ToolSessionCodes.LoadFailed, input, $"{input} could not be loaded: {MessageOf(exception)}");

    /// <summary>An exception's message can be the tool's own code, which may throw as well.</summary>
    static string MessageOf(Exception exception)
    {
        try { return exception.Message; }
        catch (Exception) { return exception.GetType().Name; }
    }

    static (string File, int Line)? PlaceIn(Exception exception, Type tool)
    {
        foreach (var frame in new StackTrace(exception, fNeedFileInfo: true).GetFrames())
            if (frame.GetFileName() is { Length: > 0 } file && IsCodeOf(tool, frame.GetMethod()?.DeclaringType))
                return (file, frame.GetFileLineNumber());
        return exception.InnerException is { } inner ? PlaceIn(inner, tool) : null;
    }

    /// <summary>Lambdas and async methods live in classes nested in the tool's.</summary>
    static bool IsCodeOf(Type tool, Type? declaring)
    {
        for (var type = declaring; type is not null; type = type.DeclaringType)
            if (type == tool || (type != typeof(RLTool) && type.IsSubclassOf(typeof(RLTool)) && tool.IsSubclassOf(type))) return true;
        return false;
    }
}
