using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace GodotRL.Tools;

/// <summary>Every open tool of a bridge, and the closed ones whose code still runs: they too keep the C# assemblies loaded.</summary>
sealed class OpenPages
{
    readonly List<OpenPage> _open = [];
    readonly List<ToolSession> _ending = [];

    public OpenPage Open(RLToolKind kind, ToolSubject subject, ToolSessionOptions options)
    {
        _ending.RemoveAll(HasEnded);
        var page = new OpenPage(new ToolSession(kind, subject, options), OwnViews.Current, Closed);
        _open.Add(page);
        return page;
    }

    /// <summary>Closes all and waits for them, <paramref name="patience"/> in total. The names of the tools that did not end.</summary>
    public string[] CloseAll(TimeSpan patience)
    {
        foreach (var page in _open.ToArray()) page.Close();
        long start = Stopwatch.GetTimestamp();
        foreach (var session in _ending)
        {
            var left = patience - Stopwatch.GetElapsedTime(start);
            session.Close(left > TimeSpan.Zero ? left : TimeSpan.Zero);
        }
        _ending.RemoveAll(HasEnded);
        return [.. _ending.Select(session => session.Kind.Label).Distinct()];
    }

    void Closed(OpenPage page)
    {
        _open.Remove(page);
        if (!HasEnded(page.Session)) _ending.Add(page.Session);
    }

    static bool HasEnded(ToolSession session) => session.Close(TimeSpan.Zero);
}
