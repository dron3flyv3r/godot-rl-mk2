using Godot;
using GodotRL.Discovery;

namespace GodotRL.Bridge;

internal static partial class RLContract
{
    /// <summary>
    /// What the session and a GDScript network (<c>RLNetwork</c>) say to each other: the session reads <see cref="Sharing"/>,
    /// then calls <see cref="Trace"/> once per stream with a request and reads the answer (<see cref="Keys"/>).
    /// </summary>
    [GdMirror(Script, Member = "")]
    public static class Network
    {
        public const string Script = "res://addons/godot_rl/runtime/network/network_contract.gd";
        /// <summary>The GDScript base every network script extends (<c>RLNetwork</c>), whose <see cref="Heads"/> is the default.</summary>
        public const string Base = "res://addons/godot_rl/runtime/network/rl_network.gd";

        /// <summary>
        /// Called with a request (the stream, its inputs with their shapes, whether it reads the action): builds the
        /// network (<c>_build()</c>), runs <c>forward()</c> or <c>_heads()</c> on recording tensors and returns what it
        /// recorded, or an error.
        /// </summary>
        public static readonly StringName Trace = "_rl_network_trace";
        /// <summary>The method a network overrides to define every head itself; then it is traced once, as the shared stream.</summary>
        public static readonly StringName Heads = "_heads";
        /// <summary>The network's property holding its <c>RLNetwork.RLSharing</c> (which heads share a body).</summary>
        public static readonly StringName Sharing = "sharing";

        /// <summary>
        /// The trace's request and answer, as Dictionaries:
        /// request <c>{stream, has_action, inputs: [{id, shape}]}</c>; answer
        /// <c>{inputs_read, nodes, features, heads, renames: [{from, to}], expected_inputs: {node id: shape}}</c>, or
        /// <c>{error: {code, path, message, file, line}}</c>. Each node is canonical graph node JSON with its <c>info</c>, as
        /// <c>NetworkGraph</c> writes it; <c>expected_inputs</c> is the input shape each layer made with one expects.
        /// </summary>
        [GdMirror(Script, Member = "RLKeys")]
        public static class Keys
        {
            public const string Stream = "stream", HasAction = "has_action", Inputs = "inputs", Id = "id", Shape = "shape",
                InputsRead = "inputs_read", Nodes = "nodes", Features = "features", Heads = "heads", Renames = "renames",
                From = "from", To = "to", Error = "error", Code = "code", Path = "path", Message = "message", File = "file",
                Line = "line", ExpectedInputs = "expected_inputs";
        }
    }
}
