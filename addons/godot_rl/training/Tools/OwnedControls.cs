using System.Collections.Generic;
using System.Linq;
using Godot;

namespace GodotRL.Tools;

/// <summary>
/// Controls an own view made or got. Any of them can hold a C# handler, and one that is left alive keeps the C# assemblies from
/// unloading, so all of them can be freed at once, also those the view never put on its page.
/// </summary>
sealed class OwnedControls
{
    readonly List<Control> _controls = [];

    public T Add<T>(T control) where T : Control
    {
        _controls.RemoveAll(known => !GodotObject.IsInstanceValid(known));
        if (!_controls.Contains(control)) _controls.Add(control);
        return control;
    }

    /// <summary>Takes a control away that may be in the middle of a signal of its own, so it is freed after this frame, or by <see cref="Free"/>.</summary>
    public static void Retire(Control control)
    {
        if (!GodotObject.IsInstanceValid(control)) return;
        control.GetParent()?.RemoveChild(control);
        control.QueueFree();
    }

    public void Free()
    {
        foreach (var control in _controls.Where(GodotObject.IsInstanceValid)) control.Free();
        _controls.Clear();
    }
}
