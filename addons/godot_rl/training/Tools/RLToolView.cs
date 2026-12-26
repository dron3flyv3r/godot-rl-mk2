using Godot;

namespace GodotRL.Tools;

/// <summary>A page of its own for one tool, found by its type argument. The host makes it, shows it and frees it, also before every build.</summary>
public abstract class RLToolView<TTool> where TTool : RLTool
{
    /// <summary>Once, when the tool has its inputs. Any Godot controls.</summary>
    public abstract Control Build(ToolPage<TTool> page);

    /// <summary>Each time the tool shows something, on the main thread.</summary>
    public abstract void Update(Result result);
}
