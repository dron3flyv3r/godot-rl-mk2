using Godot;
using GodotRL.Discovery;

namespace GodotRL.Bridge;

internal static partial class RLContract
{
    /// <summary>
    /// What an agent's observation writer and a sensor of either language say to each other. A sensor is any node with
    /// <see cref="Write"/>; the writer puts the sensor's name on the front of its keys' names before the call.
    /// </summary>
    [GdMirror(Script, Member = "")]
    public static class Sensor
    {
        public const string Script = "res://addons/godot_rl/runtime/sensors/sensor_contract.gd";

        /// <summary>Called with (writer, agent): writes the sensor's observations.</summary>
        public static readonly StringName Write = "_rl_sensor_write";
        /// <summary>Called with no arguments: whether an agent writes this sensor on its own while the sensor is below it.</summary>
        public static readonly StringName AutoCollect = "_rl_sensor_auto_collect";
        /// <summary>Called with (declaration: RLObservationDeclaration): adds the keys the sensor writes, from its settings, without running the game.</summary>
        public static readonly StringName Declare = "_rl_sensor_declare";
        /// <summary>
        /// Called with no arguments, on every sensor of every agent about to observe, before any of them is written: sensors
        /// that can work together (cameras drawn in one go) ask for what they need here.
        /// </summary>
        public static readonly StringName Prepare = "_rl_sensor_prepare";
        /// <summary>Called with no arguments: whether the sensor reads drawn pixels, so the game must run in a window.</summary>
        public static readonly StringName NeedsRendering = "_rl_sensor_needs_rendering";

        /// <summary>
        /// Members of the GDScript <c>RLObservationWriter</c> a C# sensor uses to hand over its values, scaled to -1..1:
        /// with their names while <see cref="RecordNames"/>, and each value as given with its range while <see cref="Inspect"/>.
        /// <see cref="NoteOrderChange"/> tells it that the sensor wrote its keys in another order than in its first row,
        /// <see cref="NoteRanges"/> which ranges its values were scaled from, while <see cref="RecordNames"/>.
        /// </summary>
        [GdMirror(Script, Member = "RLWriter")]
        public static class Writer
        {
            public static readonly StringName AddScaled = "add_scaled", AddScaledTensor = "add_scaled_tensor", RecordNames = "record_names",
                Inspect = "inspect", NoteOrderChange = "note_order_change", NoteRanges = "note_ranges";
        }

        /// <summary>
        /// Members of the GDScript <c>RLObservationDeclaration</c>: what a C# sensor declares through (value names, one per
        /// value, and tensors with their shapes), the script C# reads an agent's declaration through, the agent property naming its behavior, and the keys its
        /// <see cref="ToSpec"/> adds to the <see cref="ObservationSpecKeys"/> form.
        /// </summary>
        [GdMirror(Sensor.Script, Member = "RLDeclaration")]
        public static class Declaration
        {
            public const string Script = "res://addons/godot_rl/runtime/io/rl_observation_declaration.gd";
            public static readonly StringName OfAgent = "of_agent", ToSpec = "to_spec", AddValues = "add_declared", AddTensor = "add_declared_tensor";
            public const string UndeclaredSensors = "undeclared_sensors", UnreadScripts = "unread_scripts";
            /// <summary>Where each key comes from (the GDScript <c>ObservationSource</c> form), passed to the editor's network view as it is.</summary>
            public const string Sources = "sources";
            /// <summary>The behavior property every agent leaf exports, read from a scene's agents (placeholders in the editor).</summary>
            public static readonly StringName AgentBehavior = "behavior";
        }
    }
}
