using Godot;

namespace GodotRL;

/// <summary>Recognises a GDScript rule that a node or resource of the plugin asks (a stop rule, an opponent rule).</summary>
internal static class RuleScripts
{
    /// <summary>True when the resource's script is <paramref name="baseScript"/> or extends it.</summary>
    public static bool Extends(Resource? rule, string baseScript)
    {
        for (var script = rule?.GetScript().AsGodotObject() as Script; script is not null; script = script.GetBaseScript())
            if (script.ResourcePath == baseScript) return true;
        return false;
    }
}
