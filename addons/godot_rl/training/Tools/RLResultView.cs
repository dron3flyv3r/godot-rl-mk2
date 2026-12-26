using Godot;

namespace GodotRL.Tools;

/// <summary>How an own <see cref="Result"/> record looks, on any tool's page. Found by its type argument.</summary>
public abstract class RLResultView<TResult> : IResultView where TResult : Result
{
    public abstract Control Build(TResult result);

    Control IResultView.Build(Result result) => Build((TResult)result);
}
