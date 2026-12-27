using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Godot.Collections;
using GodotRL.Diagnostics;

namespace GodotRL.Tools;

/// <summary>One open tool: its session, its own page when it has one, and the results the editor holds numbers of.</summary>
sealed class OpenPage(ToolSession session, OwnViews views, Action<OpenPage> closed)
{
    readonly OwnedControls _ownResults = new();
    readonly List<Diagnostic> _viewProblems = [];
    /// <summary>Of own results in what is shown now; gone with the result.</summary>
    readonly List<Diagnostic> _resultProblems = [];
    readonly Diagnostic[] _declarationProblems = [.. views.ProblemsOf(session.Kind.ToolType)];
    Type? _viewType = views.Of(session.Kind.ToolType);
    OwnPage? _own;
    CrossedResult? _shown, _actionShown;
    PageSnapshot? _last;
    int _nextHeld;
    bool _problemsChanged;
    Dictionary? _savedAtClose;

    public ToolSession Session => session;
    public RLToolKind Kind => session.Kind;
    public bool IsClosed => _savedAtClose is not null;

    public Dictionary Poll()
    {
        session.Poll();
        var now = PageSnapshot.Of(session);
        TakeResults(now.State);
        FollowOwn(now.State);
        if (!_problemsChanged && now.IsSameAs(_last)) return [];
        _last = now;
        _problemsChanged = false;
        return Form(now);
    }

    public void ChooseInputs(string input, string[] keys)
    {
        if (Kind.Schema.Inputs.FirstOrDefault(entry => entry.Name == input) is { } entry) session.ChooseInputs(entry, keys);
    }

    public void SetOption(string option, Variant value)
    {
        if (OptionNamed(option) is { } entry) session.SetOption(entry, JsonValue.FromGodot(value));
    }

    public void Press(string action)
    {
        if (Kind.Schema.Actions.FirstOrDefault(entry => entry.Name == action) is { } entry) session.Press(entry);
    }

    public void Pick(int held, int index, bool ofAction)
    {
        if (Held(held, ofAction) is not IPickable result || index < 0 || index >= result.PickCount || OptionNamed(result.PickedOption) is not { } option) return;
        try { session.SetOption(option, result.PickedValue(index)); }
        catch (Exception e) { Add(_resultProblems, ToolFailure.Of(e, Kind).Problems); }
    }

    public Control? BuildOwn(Callable drawResult, Callable updateResult, Callable drawOptions)
    {
        if (_viewType is null) return null;
        if (drawResult.Target is null || updateResult.Target is null || drawOptions.Target is null)
            throw new ArgumentException("draw_result, update_result and draw_options must be methods of an object: C# cannot keep a lambda or a bound Callable of GDScript.");
        _own?.Free();
        _own = new OwnPage(this, _viewType, drawResult, updateResult, drawOptions);
        FollowOwn(session.State);
        return _own?.Frame;
    }

    public Control OwnResult(int held, bool ofAction)
    {
        if (Held(held, ofAction) is not { } result) return new Label();
        var type = result.GetType();
        if (views.Of(type) is not { } view)
        {
            Add(_resultProblems, [new Diagnostic(Severity.Warning, OwnViewCodes.NoResultView, type.Name, $"{type.Name} has no view."), .. views.ProblemsOf(type)]);
            return NameOf(type);
        }
        var made = new NewNodes();
        try
        {
            var control = ((IResultView)OwnViews.Create(view)).Build(result);
            return _ownResults.Add(control ?? throw new InvalidOperationException("Build returned null instead of a Control."));
        }
        catch (Exception e)
        {
            made.Free();
            Add(_resultProblems, ViewFailure.Threw(e, view).Problems);
            return NameOf(type);
        }
    }

    public Dictionary Saved()
    {
        if (_savedAtClose is not null) return _savedAtClose;
        var saved = new Dictionary();
        foreach (var (name, value) in session.Saved()) saved[name] = JsonValue.ToGodot(value);
        return saved;
    }

    /// <summary>Frees the own controls at once and cancels the tool, without waiting for it.</summary>
    public void Close()
    {
        if (IsClosed) return;
        _savedAtClose = Saved();
        _own?.Free();
        _own = null;
        _viewType = null;
        _ownResults.Free();
        _shown = _actionShown = null;
        _last = null;
        session.Close(TimeSpan.Zero);
        closed(this);
    }

    public CrossedResult Cross(ResultTree tree)
    {
        var crossed = new CrossedResult(tree, _nextHeld);
        _nextHeld = crossed.NextHeld;
        return crossed;
    }

    void FollowOwn(ToolState state)
    {
        if (_own is null) return;
        var failure = _own.Follow(state);
        foreach (var problem in _own.TakeFailedCalls()) Replace(_viewProblems, problem);
        if (failure is null) return;
        _own.Free();
        _own = null;
        _viewType = null;
        Add(_viewProblems, failure.Problems);
    }

    void TakeResults(ToolState state)
    {
        if (state.Shown == _shown?.Tree && state.ActionShown == _actionShown?.Tree) return;
        if (_resultProblems.Count > 0) _problemsChanged = true;
        _resultProblems.Clear();
        _shown = Crossed(state.Shown, _shown);
        _actionShown = Crossed(state.ActionShown, _actionShown);
    }

    /// <summary>The same result keeps its Dictionary, so progress does not send a large table again.</summary>
    CrossedResult? Crossed(ResultTree? tree, CrossedResult? before) => tree is null ? null : tree == before?.Tree ? before : Cross(tree);

    Dictionary Form(PageSnapshot now)
    {
        var state = now.State;
        var form = new Dictionary
        {
            [OpenToolHandle.Keys.Phase] = state.Phase.ToString().ToSnakeCase(),
            [OpenToolHandle.Keys.Reason] = state.Reason,
            [OpenToolHandle.Keys.MissingInput] = state.MissingInput?.Name ?? "",
            [OpenToolHandle.Keys.Fraction] = state.Fraction,
            [OpenToolHandle.Keys.ProgressText] = state.ProgressText,
            [OpenToolHandle.Keys.Problems] = EditorProblems.Of([.. state.Problems, .. _declarationProblems, .. _viewProblems, .. _resultProblems]),
            [OpenToolHandle.Keys.OwnPage] = _viewType is not null,
            [OpenToolHandle.Keys.Inputs] = now.Inputs(),
            [OpenToolHandle.Keys.Options] = now.Options(),
            [OpenToolHandle.Keys.Actions] = now.Actions(),
        };
        if (_shown is not null) form[OpenToolHandle.Keys.Result] = _shown.Root;
        if (_actionShown is not null) form[OpenToolHandle.Keys.ActionResult] = _actionShown.Root;
        return form;
    }

    Result? Held(int number, bool ofAction) => ofAction ? _actionShown?.Held(number) : _shown?.Held(number) ?? _own?.Held(number);

    ToolOptionEntry? OptionNamed(string? name) => Kind.Schema.Options.FirstOrDefault(option => option.Name == name);

    void Add(List<Diagnostic> problems, IEnumerable<Diagnostic> found)
    {
        foreach (var problem in found.Where(problem => !problems.Contains(problem)))
        {
            problems.Add(problem);
            _problemsChanged = true;
        }
    }

    /// <summary>The newest of one place in the code: a handler that fails says so again at each move of a slider.</summary>
    void Replace(List<Diagnostic> problems, Diagnostic problem)
    {
        if (problems.Contains(problem)) return;
        problems.RemoveAll(before => before.Code == problem.Code && before.Path == problem.Path);
        Add(problems, [problem]);
    }

    static Label NameOf(Type type) => new() { Text = type.Name };
}
