using Godot;
using GodotRL.Discovery;

namespace GodotRL.Bridge;

/// <summary>
/// C#'s door to <c>runtime/io/runnable_scripts.gd</c>, the one place that decides how the editor runs game code that is
/// not <c>@tool</c> (a behavior's network script, a C# config the editor loaded as a placeholder, read by the editor's
/// trace). In a game it gives back what it is given.
/// </summary>
internal static class RunnableScripts
{
    /// <summary>The script and the method C# calls.</summary>
    [GdMirror(Bridge.Script)]
    public static class Bridge
    {
        public const string Script = "res://addons/godot_rl/runtime/io/runnable_scripts.gd";
        public const string LiveResource = "live_resource";
    }

    static Script? _scripts;

    /// <summary><paramref name="resource"/>, or in the editor a running copy of it; null when its script does not compile.</summary>
    public static Resource? Live(Resource resource)
    {
        _scripts ??= GD.Load<Script>(Bridge.Script);
        return _scripts.Call(Bridge.LiveResource, resource).AsGodotObject() as Resource;
    }
}
