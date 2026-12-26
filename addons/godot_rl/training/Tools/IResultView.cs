using Godot;

namespace GodotRL.Tools;

/// <summary>An <see cref="RLResultView{TResult}"/> as the host uses it, whatever its result.</summary>
interface IResultView
{
    Control Build(Result result);
}
