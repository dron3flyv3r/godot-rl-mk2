@tool
class_name RLBehavior
extends Resource
## What a group of agents shares: name, mode, the trained model, and how training runs.

## Mirrors GodotRL.Bridge.BehaviorMode.
enum BehaviorMode { TRAIN, INFERENCE, HEURISTIC }

@export var behavior_name: StringName = &"agent"
@export var mode: BehaviorMode = BehaviorMode.TRAIN
## The model played in INFERENCE mode (and by default after training).
@export var model: RLModel
## Pick the most likely action instead of sampling.
@export var deterministic := true
## The algorithm config (an RLAlgorithmConfig resource, C#). Ignored in non-.NET and web builds.
@export var algorithm: Resource


func get_display_name() -> String:
	return String(behavior_name)
