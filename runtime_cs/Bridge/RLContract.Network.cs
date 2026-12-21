using Godot;
using GodotRL.Discovery;

namespace GodotRL.Bridge;

internal static partial class RLContract
{
    /// <summary>What the session and a GDScript network (<c>RLNetwork</c>) say to each other.</summary>
    [GdMirror(Script, Member = "")]
    public static class Network
    {
        public const string Script = "res://addons/godot_rl/runtime/network/network_contract.gd";

        /// <summary>
        /// Called with a request (the stream, its inputs with their shapes, whether it reads the action) after
        /// <c>_build()</c>: runs <c>forward()</c> or <c>heads()</c> on recording tensors and returns the recorded graph JSON.
        /// </summary>
        public static readonly StringName Trace = "_rl_network_trace";
    }
}
