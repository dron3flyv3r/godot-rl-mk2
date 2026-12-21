@tool
class_name RLBehavior
extends Resource
## What a group of agents shares: name, mode, the trained model, how its agents decide, and how training runs.

const AgentSettings := preload("res://addons/godot_rl/runtime/agents/agent_settings.gd")

## Mirrors GodotRL.Bridge.BehaviorMode.
enum BehaviorMode { TRAIN, INFERENCE, HEURISTIC }

## Empty: the resource's file name. Two different behavior resources with one name is a diagnostic
## (behavior.duplicate_name), so fresh behaviors of two scenes never merge silently.
@export var behavior_name: StringName
@export var mode: BehaviorMode = BehaviorMode.TRAIN
## The model played in INFERENCE mode (and by default after training).
@export var model: RLModel
## Pick the most likely action instead of sampling.
@export var deterministic := true
## Decide every n physics ticks. Each agent of this behavior uses it unless the agent overrides it (RLInherit).
@export_range(1, 100, 1) var decision_period := AgentSettings.DEFAULT_DECISION_PERIOD
## Repeat the last actions between decisions. Each agent of this behavior uses it unless the agent overrides it.
@export var repeat_actions := AgentSettings.DEFAULT_REPEAT_ACTIONS
## Train with this behavior's own algorithm below instead of the Academy's default algorithm.
@export var override_algorithm := false:
	set(value):
		override_algorithm = value
		RLInherit.changed(self)
## The algorithm config (an RLAlgorithmConfig resource, C#); used only while override_algorithm is on. Ignored in
## non-.NET and web builds; the hint names the C# base, so the Inspector offers only configs, and the script still
## loads without .NET.
@export_custom(PROPERTY_HINT_RESOURCE_TYPE, "RLAlgorithmConfig") var algorithm: Resource
## The network trained for this behavior: a script that extends RLNetwork (GDScript) or RLCsNetwork (C#). Empty: the
## algorithm's default network.
@export_custom(PROPERTY_HINT_RESOURCE_TYPE, "RLNetwork,RLCsNetwork") var network: Resource


## A value whose override flag is off is read-only in the Inspector (RLInherit).
func _validate_property(property: Dictionary) -> void:
	RLInherit.validate_property(self, property)


## The algorithm config in force: this behavior's own when it overrides, else `inherited` (the Academy's default).
func algorithm_or(inherited: Resource) -> Resource:
	return RLInherit.resolve(override_algorithm, algorithm, inherited)


## True when an algorithm is set but override_algorithm is off, so the set config is not used.
func algorithm_ignored() -> bool:
	return not override_algorithm and algorithm != null


func get_display_name() -> String:
	if behavior_name.is_empty():
		return resource_path.get_file().get_basename()
	return String(behavior_name)
