using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using GodotRL.Diagnostics;

namespace GodotRL.Tools;

/// <summary>An exception as the user reads it: its message and, when its author's own code is on the stack, the file and line there.</summary>
public sealed record ToolFailure(string Reason, IReadOnlyList<Diagnostic> Problems)
{
    public static ToolFailure Of(Exception exception, RLToolKind kind)
    {
        ArgumentNullException.ThrowIfNull(kind);
        return Of(exception, kind.ToolType, kind.Id, ToolSessionCodes.Threw);
    }

    /// <param name="author">The class whose code threw: a tool or a view of one.</param>
    /// <param name="name">What the problem names when no file is known.</param>
    /// <param name="caller">Where the exception was caught, when that is inside a call the author's code made: the exception does not know the way up from there.</param>
    public static ToolFailure Of(Exception exception, Type author, string name, DiagnosticCode code, StackTrace? caller = null)
    {
        ArgumentNullException.ThrowIfNull(exception);
        if (exception is DiagnosticException { Diagnostics: { HasErrors: true } diagnostics })
            return new(diagnostics.All.First(d => d.Severity == Severity.Error).Message, diagnostics.All);
        var place = PlaceIn(exception, author) ?? (caller is null ? null : PlaceIn(caller, author));
        string message = MessageOf(exception);
        string reason = place is var (file, line) ? $"{message} ({Path.GetFileName(file)}:{line})" : message;
        string path = place is var (fullFile, fullLine) ? $"{fullFile}:{fullLine}" : name;
        return new(reason, [new Diagnostic(Severity.Error, code, path, message)]);
    }

    internal static DiagnosticException WhileLoading(string input, Exception exception) =>
        exception as DiagnosticException ?? DiagnosticException.Of(ToolSessionCodes.LoadFailed, input, $"{input} could not be loaded: {MessageOf(exception)}");

    /// <summary>An exception's message can be the tool's own code, which may throw as well.</summary>
    static string MessageOf(Exception exception)
    {
        try { return exception.Message; }
        catch (Exception) { return exception.GetType().Name; }
    }

    static (string File, int Line)? PlaceIn(Exception exception, Type author) =>
        PlaceIn(new StackTrace(exception, fNeedFileInfo: true), author) ?? (exception.InnerException is { } inner ? PlaceIn(inner, author) : null);

    static (string File, int Line)? PlaceIn(StackTrace stack, Type author)
    {
        foreach (var frame in stack.GetFrames())
            if (frame.GetFileName() is { Length: > 0 } file && IsCodeOf(author, frame.GetMethod()?.DeclaringType))
                return (file, frame.GetFileLineNumber());
        return null;
    }

    /// <summary>
    /// Lambdas and async methods live in classes nested in the author's. A base class of the author's counts, but not GodotRL's own (RLTool),
    /// which is the one directly under object.
    /// </summary>
    static bool IsCodeOf(Type author, Type? declaring)
    {
        for (var type = declaring; type is not null; type = type.DeclaringType)
            if (type == author || (type.BaseType != typeof(object) && author.IsSubclassOf(type))) return true;
        return false;
    }
}
