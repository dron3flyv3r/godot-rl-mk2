using System;
using System.Linq.Expressions;
using System.Threading.Tasks;
using Godot;

namespace GodotRL.Tools;

/// <summary>What an <see cref="RLToolView{TTool}"/> gets of its tool, typed by the tool's own properties. Main thread only.</summary>
public sealed class ToolPage<TTool> where TTool : RLTool
{
    /// <summary>An input or the current value of an option.</summary>
    public T Get<T>(Expression<Func<TTool, T>> property) => throw new NotImplementedException();
    /// <summary>Sets an option; the tool runs again.</summary>
    public void Set<T>(Expression<Func<TTool, T>> option, T value) => throw new NotImplementedException();
    public void Press(Expression<Func<TTool, Func<ToolRun, Task>>> action) => throw new NotImplementedException();
    /// <summary>The editor's own picture of a built-in result.</summary>
    public Control Place(Result result) => throw new NotImplementedException();
    /// <summary>A place whose result changes.</summary>
    public ResultSlot Slot() => throw new NotImplementedException();
    /// <summary>The option controls of a normal page.</summary>
    public Control Options() => throw new NotImplementedException();
}
