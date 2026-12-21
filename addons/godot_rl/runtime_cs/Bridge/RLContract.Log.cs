using Godot;
using GodotRL.Discovery;

namespace GodotRL.Bridge;

internal static partial class RLContract
{
    /// <summary>
    /// How a diagnostic the C# log reports reaches the GDScript log's listeners (the scene check, the editor link): it is
    /// made into an <c>RLDiagnostic</c> (<see cref="Make"/>) and handed to <c>RLLog</c> (<see cref="Deliver"/>), which does
    /// not print it again.
    /// </summary>
    [GdMirror(Script, Member = "")]
    public static class Log
    {
        public const string Script = "res://addons/godot_rl/runtime/log_contract.gd";
        public const string LogScript = "res://addons/godot_rl/runtime/rl_log.gd";
        public const string DiagnosticScript = "res://addons/godot_rl/runtime/rl_diagnostic.gd";

        /// <summary>A static of <see cref="LogScript"/>, called with the <c>RLDiagnostic</c>.</summary>
        public static readonly StringName Deliver = "deliver";
        /// <summary>A static of <see cref="DiagnosticScript"/>, called with (severity, code, path, message).</summary>
        public static readonly StringName Make = "make";
    }
}
