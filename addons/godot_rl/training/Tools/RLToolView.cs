using Godot;

namespace GodotRL.Tools;

/// <summary>
/// A page of its own for one tool, found by its type argument. The host makes it, shows it and frees it, also before every build. Other
/// inputs get another view object; a followed input that grew keeps it.
/// </summary>
public abstract class RLToolView<TTool> : IToolView where TTool : RLTool
{
    /// <summary>Once, when the tool has its inputs. Any Godot controls.</summary>
    public abstract Control Build(ToolPage<TTool> page);

    /// <summary>Each time the tool's Run shows something, on the main thread. What an action shows is under the page, drawn by the host.</summary>
    public abstract void Update(Result result);

    Control IToolView.Build(OwnPage page) => Build(new ToolPage<TTool>(page));
}
