using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using Godot;

namespace GodotRL.Tools;

/// <summary>
/// The own view of an open tool, in a frame that stays while views come and go: one is made when the tool has its inputs and another when
/// it gets others. The first error of a view ends the page, and the host shows the normal one.
/// </summary>
sealed class OwnPage(OpenPage page, Type viewType, Callable drawResult, Callable drawOptions)
{
    readonly OwnedControls _controls = new();
    /// <summary>What the view placed: a click in one of them finds its row here.</summary>
    readonly List<(Control Control, CrossedResult Result)> _placed = [];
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
                _view!.Update(shown.Result);
            }
            return null;
        }
        catch (Exception e) { return ToolFailure.Of(e, viewType, viewType.Name, OwnViewCodes.Threw); }
    }

    public void Free()
    {
        DropView();
        _inputs = null;
        if (GodotObject.IsInstanceValid(Frame)) Frame.Free();
    }

    public object? Get(LambdaExpression property)
    {
        if (ToolMember.InputOf(page.Kind.Schema, property) is { } input) return _inputs?[input];
        return page.Session.OptionSetting(ToolMember.OptionOf(page.Kind.Schema, property));
    }

    public void Set(LambdaExpression option, object? value) => page.Session.SetOption(ToolMember.OptionOf(page.Kind.Schema, option), value);

    public void Press(LambdaExpression action) => page.Session.Press(ToolMember.ActionOf(page.Kind.Schema, action));

    public Control Place(Result result)
    {
        var crossed = page.Cross(ResultTree.Of(result));
        _placed.RemoveAll(placed => !GodotObject.IsInstanceValid(placed.Control) || placed.Control.IsQueuedForDeletion());
        _placing = crossed;
        try
        {
            var control = Own(Drawn(drawResult.Call(crossed.Root)));
            _placed.Add((control, crossed));
            return control;
        }
        finally { _placing = null; }
    }

    public Control Options() => Own(Drawn(drawOptions.Call()));

    public T Own<T>(T control) where T : Control => _controls.Add(control);

    public Result? Held(int number) => _placing?.Held(number) ?? _placed
        .Where(placed => GodotObject.IsInstanceValid(placed.Control) && !placed.Control.IsQueuedForDeletion())
        .Select(placed => placed.Result.Held(number)).FirstOrDefault(held => held is not null);

    void Build()
    {
        _view = (IToolView)OwnViews.Create(viewType);
        var control = _view.Build(this) ?? throw new InvalidOperationException($"{viewType.Name}.Build returned null instead of a Control.");
        Frame.AddChild(Own(control));
    }

    void DropView()
    {
        _view = null;
        _updated = null;
        _placed.Clear();
        _controls.Free();
    }

    /// <summary>The editor logged why it could not draw; the view still gets a control.</summary>
    static Control Drawn(Variant drawn) => drawn.VariantType == Variant.Type.Object && drawn.AsGodotObject() is Control control ? control : new Control();
}
