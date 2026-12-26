using Godot;

namespace GodotRL.Tools;

/// <summary>A place in an own view that shows one result at a time. Made by <see cref="ToolPage{TTool}.Slot"/>.</summary>
public sealed class ResultSlot
{
    readonly OwnPage _page;
    Control? _shown;

    internal ResultSlot(OwnPage page)
    {
        _page = page;
        Control = page.Own(new MarginContainer());
    }

    public Control Control { get; }

    /// <summary>A result of the same kind as the one before changes the control that is there, so a zoom, a sorting and the place scrolled to stay.</summary>
    public void Show(Result result)
    {
        if (!GodotObject.IsInstanceValid(Control)) return;
        var next = _page.Place(result, _shown);
        if (next == _shown) return;
        if (_shown is not null) OwnedControls.Retire(_shown);
        Control.AddChild(next);
        _shown = next;
    }
}
