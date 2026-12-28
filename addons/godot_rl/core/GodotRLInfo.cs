using GodotRL.Discovery;

namespace GodotRL;

/// <summary>The framework's own facts. The editor reads the version from its GDScript twin (a cached layout names it).</summary>
[GdMirror("res://addons/godot_rl/editor/common/plugin_info.gd", Member = "")]
public static class GodotRLInfo
{
    /// <summary>Framework version, written into every exported model and every calibrated layout.</summary>
    public const string Version = "0.4.0-dev";
}
