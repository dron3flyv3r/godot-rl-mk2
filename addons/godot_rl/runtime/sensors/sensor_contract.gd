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
## Called with no arguments, on every sensor of every agent about to observe, before any of them is written: sensors that
## can work together (cameras drawn in one go) ask for what they need here.
const PREPARE := &"_rl_sensor_prepare"
## Called with no arguments: whether the sensor reads drawn pixels, so the game must run in a window.
const NEEDS_RENDERING := &"_rl_sensor_needs_rendering"


## Members of RLObservationWriter a C# sensor uses: its values already scaled to -1..1, with their names while
## RECORD_NAMES, and each value as given with its range while INSPECT. NOTE_ORDER_CHANGE tells it that the sensor wrote
## its keys in another order than in its first row, NOTE_RANGES the ranges its values were scaled from, while RECORD_NAMES.
class RLWriter:
	const ADD_SCALED := &"add_scaled"
	const ADD_SCALED_TENSOR := &"add_scaled_tensor"
	const RECORD_NAMES := &"record_names"
	const INSPECT := &"inspect"
	const NOTE_ORDER_CHANGE := &"note_order_change"
	const NOTE_RANGES := &"note_ranges"


## Members of RLObservationDeclaration a C# sensor uses to declare its keys (value names, one per value, and tensors
## with their shapes), the script C# reads an agent's declaration through, the agent property naming its behavior, and
## the keys its to_spec() adds to the SpecKeys.RLObservationSpec form.
class RLDeclaration:
	const SCRIPT := "res://addons/godot_rl/runtime/io/rl_observation_declaration.gd"
	const OF_AGENT := &"of_agent"
	const TO_SPEC := &"to_spec"
	const ADD_VALUES := &"add_declared"
	const ADD_TENSOR := &"add_declared_tensor"
	const UNDECLARED_SENSORS := "undeclared_sensors"
	const UNREAD_SCRIPTS := "unread_scripts"
	## Where each key comes from (ObservationSource.to_dict() entries), which the editor's network view shows.
	const SOURCES := "sources"
	## The behavior property every agent leaf exports.
	const AGENT_BEHAVIOR := &"behavior"
