@tool
class_name RLBehavior
extends Resource
## What all agents of one kind share: whether they train or play, the model they play, and how often they decide.

const AgentSettings := preload("res://addons/godot_rl/runtime/agents/agent_settings.gd")

## What the agents do: TRAIN learns under an `RLAcademy`, INFERENCE plays the Model, HEURISTIC runs your `_heuristic()`.
##
## Mirrors GodotRL.Bridge.BehaviorMode.
enum BehaviorMode { TRAIN, INFERENCE, HEURISTIC }
## When the agents decide. PERIODIC: every **Decision Period**. ON_REQUEST: only when the game calls `request_decision()`, for
## turns.
enum DecisionMode { PERIODIC, ON_REQUEST }

## The name of the behavior in training, runs and model files. Empty: the name of the resource file.
##
## Two different behavior resources with one name is a diagnostic (behavior.duplicate_name), so fresh behaviors of two
## scenes never merge silently.
@export var behavior_name: StringName
## Whether the agents train, play the Model or obey your `_heuristic()`. A change applies from the next decision.
@export var mode: BehaviorMode = BehaviorMode.TRAIN
## The trained model the agents play in Inference mode.
@export var model: RLModel
## Always take the most likely action. Off: the agent draws its actions by their probabilities, so it varies.
## An agent reads it when it starts to play a model, so set it before that.
@export var deterministic := true
## Whether the agents decide at a steady rate or only when the game asks. An agent can set its own.
@export var decision_mode := DecisionMode.PERIODIC:
	set(value):
		decision_mode = value
		RLInherit.changed(self)
## Physics ticks between two decisions, in **Periodic** mode. An agent can set its own.
@export_range(1, 100, 1) var decision_period := AgentSettings.DEFAULT_DECISION_PERIOD
## Call `_on_actions()` with the last actions on the ticks between two decisions too, in **Periodic** mode. An agent can set
## its own.
@export var repeat_actions := AgentSettings.DEFAULT_REPEAT_ACTIONS
## Share the agents' decisions out over the ticks of a **Decision Period**, so many agents do not all decide in one tick. Each
## agent's first decision in an episode waits for its turn, less than one period. For a finished game: training ignores it.
@export var spread_decisions := false
## Train this behavior with its own Algorithm instead of the Academy's **Default Algorithm**.
@export var override_algorithm := false:
	set(value):
		override_algorithm = value
		RLInherit.changed(self)
## The algorithm that trains this behavior, used while Override Algorithm is on. Playing a model does not
## use it, and it may stay set in a game you export without .NET.
##
## An RLAlgorithmConfig resource (C#); the hint names the C# base, so the Inspector offers only configs, and the script
## still loads without .NET.
@export_custom(PROPERTY_HINT_RESOURCE_TYPE, "RLAlgorithmConfig") var algorithm: Resource
## The network to train: a script that extends `RLNetwork` (GDScript) or `RLCsNetwork` (C#). Empty: the algorithm's
## default network.
@export_custom(PROPERTY_HINT_RESOURCE_TYPE, "RLNetwork,RLCsNetwork") var network: Resource


## A value that is not used is read-only in the Inspector: one whose override flag is off (RLInherit), or the rate of agents that
## wait to be asked.
func _validate_property(property: Dictionary) -> void:
	RLInherit.validate_property(self, property)
	if decision_mode == DecisionMode.ON_REQUEST and property.name in [&"decision_period", &"repeat_actions", &"spread_decisions"]:
		property.usage |= PROPERTY_USAGE_READ_ONLY


# docs: internal
## The algorithm config in force: this behavior's own when it overrides, else `inherited` (the Academy's default).
func algorithm_or(inherited: Resource) -> Resource:
	return RLInherit.resolve(override_algorithm, algorithm, inherited)


# docs: internal
## True when an algorithm is set but override_algorithm is off, so the set config is not used.
func algorithm_ignored() -> bool:
	return not override_algorithm and algorithm != null


## The Behavior Name, or the file name of the resource when that is empty.
func get_display_name() -> String:
	if behavior_name.is_empty():
		return resource_path.get_file().get_basename()
	return String(behavior_name)
