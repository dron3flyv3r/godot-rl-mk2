extends RefCounted
## What an agent's observation writer and a sensor of either language say to each other. A sensor is any node with
## WRITE (RLSensor, RLSensor2D, RLSensor3D, and an outside leaf built on them); its language does not matter. Writer
## holds the writer methods a C# sensor calls to hand over the values it wrote.
## runtime_cs/Bridge/RLContract.Sensor.cs holds the same names. Preloaded, no class_name.

const SCRIPT := "res://addons/godot_rl/runtime/sensors/sensor_contract.gd"

## Called with (writer: RLObservationWriter, agent: Node): writes the sensor's observations. The writer has already
## put the sensor's name on the front of its keys' names.
const WRITE := &"_rl_sensor_write"
## Called with no arguments: whether an agent writes this sensor on its own while the sensor is below it.
const AUTO_COLLECT := &"_rl_sensor_auto_collect"
## Called with (declaration: RLObservationDeclaration): adds the keys the sensor writes, from its settings, without
## running the game.
const DECLARE := &"_rl_sensor_declare"


## Members of RLObservationWriter a C# sensor uses: its values already scaled to -1..1, with their names while
## RECORD_NAMES, and each value as given with its range while INSPECT.
class Writer:
	const ADD_SCALED := &"add_scaled"
	const ADD_SCALED_TENSOR := &"add_scaled_tensor"
	const RECORD_NAMES := &"record_names"
	const INSPECT := &"inspect"
