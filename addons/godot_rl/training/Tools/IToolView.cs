using Godot;

namespace GodotRL.Tools;

/// <summary>An <see cref="RLToolView{TTool}"/> as the host uses it, whatever its tool.</summary>
interface IToolView
{
    Control Build(OwnPage page);
    void Update(Result result);
}
