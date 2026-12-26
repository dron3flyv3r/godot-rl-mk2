using System;
using Godot;

namespace GodotRL.Tools;

/// <summary>A place in an own view that shows one result at a time. Made by <see cref="ToolPage{TTool}.Slot"/>.</summary>
public sealed class ResultSlot
{
    public Control Control => throw new NotImplementedException();
    public void Show(Result result) => throw new NotImplementedException();
}
