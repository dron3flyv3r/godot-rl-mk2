@tool
extends RefCounted
## Where a declared observation comes from: a static key variable of the agent's scripts ("ShooterAgent.CAMERA"), or
## a sensor below the agent. RLObservationDeclaration keeps one per agent key, and one per sensor for each network
## input the sensor writes. The network view shows them on its inputs. They are no part of the network (nor of its
## hash): renaming a variable or a sensor's script changes no weight. Crosses to C# and back in the to_dict() form
## (Keys). Preloaded, no class_name.

enum Kind {
	## A static RLObservationKey variable (or an Array of them) of the agent's script or a game script it extends.
	AGENT_KEY,
	## A sensor below the agent, of either language.
	SENSOR,
}


const SCRIPT := "res://addons/godot_rl/runtime/io/observation_source.gd"


## The to_dict() form's keys.
class Keys:
	const INPUT := "input"
	const KIND := "kind"
	const SCRIPT := "script"
	const MEMBER := "member"
	const NODE := "node"


## The network input it is part of: RLInputs.VECTOR for a value key, else the tensor's full name.
var input := ""
var kind := Kind.AGENT_KEY
## The name the declaring script goes by (ScriptName): the agent script that holds the variable, or the sensor's.
var script_name := ""
## The agent key's variable ("CAMERA"); empty for a sensor.
var member := ""
## The sensor node's name; empty for an agent key.
var node := ""


static func agent_key(input_: String, script_name_: String, member_: String) -> RefCounted:
	var source: RefCounted = load(SCRIPT).new()
	source.input = input_
	source.kind = Kind.AGENT_KEY
	source.script_name = script_name_
	source.member = member_
	return source


static func sensor(input_: String, script_name_: String, node_: String) -> RefCounted:
	var source: RefCounted = load(SCRIPT).new()
	source.input = input_
	source.kind = Kind.SENSOR
	source.script_name = script_name_
	source.node = node_
	return source


static func from_dict(entry: Dictionary) -> RefCounted:
	var source: RefCounted = load(SCRIPT).new()
	source.input = String(entry.get(Keys.INPUT, ""))
	source.kind = int(entry.get(Keys.KIND, Kind.AGENT_KEY))
	source.script_name = String(entry.get(Keys.SCRIPT, ""))
	source.member = String(entry.get(Keys.MEMBER, ""))
	source.node = String(entry.get(Keys.NODE, ""))
	return source


func to_dict() -> Dictionary:
	return {Keys.INPUT: input, Keys.KIND: kind, Keys.SCRIPT: script_name, Keys.MEMBER: member, Keys.NODE: node}


func is_sensor() -> bool:
	return kind == Kind.SENSOR


func equals(other: RefCounted) -> bool:
	return to_dict() == other.to_dict()

