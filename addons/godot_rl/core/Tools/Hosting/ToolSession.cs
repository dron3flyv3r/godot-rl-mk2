using System;
using System.Collections.Generic;
using System.Text.Json;

namespace GodotRL.Tools;

/// <summary>
/// One open tool: loads its inputs, runs it, runs it again after changes, one call at a time. No Godot: the editor's page, a test and a
/// script use it alike. The methods return at once; the work happens on a background task. It keeps no timer and no thread of its own.
/// </summary>
public sealed class ToolSession : IDisposable
{
    public ToolSession(RLToolKind kind, ToolSubject subject, ToolSessionOptions? options = null) => throw new NotImplementedException();

    public RLToolKind Kind => throw new NotImplementedException();
    public ToolState State => throw new NotImplementedException();

    public IReadOnlyList<ToolCandidate> InputCandidates(ToolInputEntry input) => throw new NotImplementedException();
    public IReadOnlyList<string> ChosenInputs(ToolInputEntry input) => throw new NotImplementedException();
    public void ChooseInputs(ToolInputEntry input, IReadOnlyList<string> keys) => throw new NotImplementedException();

    public IReadOnlyList<ToolCandidate> OptionCandidates(ToolOptionEntry option) => throw new NotImplementedException();
    public JsonElement? OptionValue(ToolOptionEntry option) => throw new NotImplementedException();
    public void SetOption(ToolOptionEntry option, JsonElement value) => throw new NotImplementedException();
    /// <summary>For own views and picks, which hold the value itself.</summary>
    public void SetOption(ToolOptionEntry option, object? value) => throw new NotImplementedException();

    public void Press(ToolActionEntry action) => throw new NotImplementedException();
    public void Cancel() => throw new NotImplementedException();

    /// <summary>Looks for growth of followed inputs, at most once per <see cref="ToolSessionOptions.FollowInterval"/>; the owner calls it often.</summary>
    public void Poll() => throw new NotImplementedException();

    /// <summary>Cancels and waits; false when the tool did not end in time (its code still runs and keeps the assemblies loaded).</summary>
    public bool Close(TimeSpan patience) => throw new NotImplementedException();

    public void Dispose() => Close(TimeSpan.Zero);
}
