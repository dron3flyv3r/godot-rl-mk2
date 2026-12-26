using System;
using System.Linq.Expressions;
using System.Threading.Tasks;
using Godot;

namespace GodotRL.Tools;

/// <summary>
/// What an <see cref="RLToolView{TTool}"/> gets of its tool, typed by the tool's own properties. Main thread only. After the page is closed
/// it does nothing and gives default values. What a call here throws is also shown on the page: Godot keeps what a signal handler throws to itself.
/// </summary>
public sealed class ToolPage<TTool> where TTool : RLTool
{
    readonly OwnPage _page;

    internal ToolPage(OwnPage page) => _page = page;

    /// <summary>An input or the current value of an option. The default value when there is none.</summary>
    public T Get<T>(Expression<Func<TTool, T>> property) => _page.Get(property) is { } value ? (T)value : default!;

    /// <summary>
    /// Sets an option; the tool runs again. A slider's double may go into a float option, and into an int option when it is a whole number.
    /// </summary>
    public void Set<T>(Expression<Func<TTool, T>> option, T value) => _page.Set(option, value);

    public void Press(Expression<Func<TTool, Func<ToolRun, Task>>> action) => _page.Press(action);

    /// <summary>The editor's own picture of a built-in result, or the own view of an own one.</summary>
    public Control Place(Result result) => _page.Place(result);

    /// <summary>A place whose result changes.</summary>
    public ResultSlot Slot() => new(_page);

    /// <summary>The option controls of a normal page.</summary>
    public Control Options() => _page.Options();
}
