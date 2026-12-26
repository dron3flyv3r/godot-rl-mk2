using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using Godot;
using GodotRL.Diagnostics;

namespace GodotRL.Tools;

/// <summary>
/// The own view of an open tool, in a frame that stays while views come and go: one is made when the tool has its inputs and another when
/// it gets others. The first error of a view ends the page, and the host shows the normal one.
/// </summary>
sealed class OwnPage(OpenPage page, Type viewType, Callable drawResult, Callable updateResult, Callable drawOptions)
{
    readonly OwnedControls _controls = new();
    /// <summary>What the view placed: a click in one of them finds its row here.</summary>
    readonly List<(Control Control, CrossedResult Result)> _placed = [];
    /// <summary>What the page could not do for the view, until the host takes it.</summary>
    readonly List<(Exception Thrown, ToolFailure Failure)> _failedCalls = [];
    CrossedResult? _placing;
    IToolView? _view;
    ToolInputs? _inputs;
    ResultTree? _updated;

    public Control Frame { get; } = new MarginContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };

    /// <summary>Brings the view up to date with the tool; the error when it throws.</summary>
    public ToolFailure? Follow(ToolState state)
    {
        if (!GodotObject.IsInstanceValid(Frame)) return null;
        try
        {
            if (_view is not null && state.Inputs?.Opening != _inputs?.Opening) DropView();
            _inputs = state.Inputs;
            if (_inputs is null) return null;
            if (_view is null) Build();
            if (state.Shown is { } shown && shown != _updated && state.ShownOpening == _inputs.Opening)
            {
                _updated = shown;
                CleaningUp(() => _view!.Update(shown.Result));
            }
            return null;
        }
        catch (Exception e)
        {
            _failedCalls.RemoveAll(call => call.Thrown == e);
            return ViewFailure.Threw(e, viewType);
        }
    }

    public IReadOnlyList<Diagnostic> TakeFailedCalls()
    {
        if (_failedCalls.Count == 0) return [];
        Diagnostic[] failed = [.. _failedCalls.SelectMany(call => call.Failure.Problems)];
        _failedCalls.Clear();
        return failed;
    }

    public void Free()
    {
        DropView();
        _inputs = null;
        if (GodotObject.IsInstanceValid(Frame)) Frame.Free();
    }

    public object? Get(LambdaExpression property) => Asked(() => OptionCast.Apply(property, ValueOf(property)));

    public void Set(LambdaExpression option, object? value) => Asked(() => page.Session.SetOption(ToolMember.OptionOf(page.Kind.Schema, option), value));

    public void Press(LambdaExpression action) => Asked(() => page.Session.Press(ToolMember.ActionOf(page.Kind.Schema, action)));

    /// <param name="shown">A control this gave before: it shows the result when it can, and is given back then.</param>
    public Control Place(Result result, Control? shown = null) => Asked(() =>
    {
        var crossed = page.Cross(ResultTree.Of(result));
        _placing = crossed;
        try
        {
            var control = shown is not null && IsAlive(shown) && updateResult.Call(shown, crossed.Root).AsBool() ? shown : Own(Drawn(drawResult.Call(crossed.Root)));
            _placed.RemoveAll(placed => placed.Control == control || !IsAlive(placed.Control));
            _placed.Add((control, crossed));
            return control;
        }
        finally { _placing = null; }
    });

    public Control Options() => Asked(() => Own(Drawn(drawOptions.Call())));

    public T Own<T>(T control) where T : Control => _controls.Add(control);

    public Result? Held(int number) => _placing?.Held(number) ?? _placed
        .Where(placed => IsAlive(placed.Control))
        .Select(placed => placed.Result.Held(number)).FirstOrDefault(held => held is not null);

    void Build() => CleaningUp(() =>
    {
        _view = (IToolView)OwnViews.Create(viewType);
        Frame.AddChild(Own(_view.Build(this) ?? throw new InvalidOperationException("Build returned null instead of a Control.")));
    });

    /// <summary>Runs the view's own code; when it throws, the view goes with everything that code made.</summary>
    void CleaningUp(Action call)
    {
        var made = new NewNodes();
        try { call(); }
        catch
        {
            DropView();
            made.Free();
            throw;
        }
    }

    void DropView()
    {
        _view = null;
        _updated = null;
        _placed.Clear();
        _controls.Free();
    }

    object? ValueOf(LambdaExpression property)
    {
        if (ToolMember.InputOf(page.Kind.Schema, property) is { } input) return _inputs?[input];
        return page.Session.OptionSetting(ToolMember.OptionOf(page.Kind.Schema, property));
    }

    /// <summary>Runs what the view asks for. An error goes on to the view, but one in a signal handler ends in Godot, so the host hears of it too.</summary>
    T Asked<T>(Func<T> call)
    {
        try { return call(); }
        catch (Exception e)
        {
            _failedCalls.Add((e, ViewFailure.CallFailed(e, viewType)));
            throw;
        }
    }

    void Asked(Action call) => Asked(() =>
    {
        call();
        return true;
    });

    static bool IsAlive(Control control) => GodotObject.IsInstanceValid(control) && !control.IsQueuedForDeletion();

    /// <summary>The editor logged why it could not draw; the view still gets a control.</summary>
    static Control Drawn(Variant drawn) => drawn.VariantType == Variant.Type.Object && drawn.AsGodotObject() is Control control ? control : new Control();
}
