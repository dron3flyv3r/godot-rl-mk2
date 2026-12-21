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
        /// Members of the GDScript <c>RLObservationWriter</c> a C# sensor uses to hand over its values, scaled to -1..1:
        /// with their names while <see cref="RecordNames"/>, and each value as given with its range while <see cref="Inspect"/>.
        /// </summary>
        public static class Writer
        {
            public static readonly StringName AddScaled = "add_scaled", AddScaledTensor = "add_scaled_tensor", RecordNames = "record_names",
                Inspect = "inspect";
        }
    }
}
