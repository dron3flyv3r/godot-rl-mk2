@tool
class_name RLBehavior
extends Resource
## What a group of agents shares: name, mode, the trained model, and how training runs.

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
## The algorithm config (an RLAlgorithmConfig resource, C#). Ignored in non-.NET and web builds; the
## hint names the C# base, so the Inspector offers only configs, and the script still loads without .NET.
@export_custom(PROPERTY_HINT_RESOURCE_TYPE, "RLAlgorithmConfig") var algorithm: Resource


func get_display_name() -> String:
	if behavior_name.is_empty():
		return resource_path.get_file().get_basename()
	return String(behavior_name)
