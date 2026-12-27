extends Node
## Lets the model of a launch (RLLaunchRequest.model) play every agent it fits, whatever their behaviors say. Works on the
## running agents only, so neither the scene nor a behavior changes. It looks at each agent once: right before the agents'
## stepper, and as a match starts, for agents the game made in _on_reset(). Preloaded, no class_name.

const AgentStepper := preload("res://addons/godot_rl/runtime/agents/agent_stepper.gd")
const LaunchCodes := preload("res://addons/godot_rl/runtime/launch/launch_codes.gd")
const ModelFit := preload("res://addons/godot_rl/runtime/launch/model_fit.gd")
const RLContract := preload("res://addons/godot_rl/runtime/rl_contract.gd")
## Ticks after which the model should have found an agent.
const PATIENCE := 60

var model: RLModel
## The file the model comes from.
var path := ""
## Held so that every agent shares it.
var _policy: RLPolicy
var _version := -1
## Instance ids of the agent cores looked at.
var _seen := {}
var _plays_somebody := false
var _ticks := 0


func _init() -> void:
	name = &"ModelCasting"
	process_physics_priority = AgentStepper.PRIORITY - 2


## Reads the model file at `path_`; null when it cannot, or when the model cannot run: `problems` then says why.
static func of_file(path_: String, problems: Array[RLDiagnostic]) -> Node:
	var model_ := RLModel.load_file(path_, problems)
	var policy := model_.shared_policy(problems) if model_ != null else null
	if policy == null:
		return null
	var casting := new()
	casting.model = model_
	casting.path = path_
	casting._policy = policy
	return casting


func _physics_process(_delta: float) -> void:
	cast()
	_ticks += 1
	if _ticks == PATIENCE and not _plays_somebody:
		RLLog.warn_once(LaunchCodes.MODEL_FITS_NOBODY, "The model fits no agent in the scene.", path)


func cast() -> void:
	var stepper := AgentStepper.current()
	if stepper == null or stepper.version() == _version:
		return
	_version = stepper.version()
	for agent: Node in stepper.agents().duplicate():
		if agent != null:
			_look_at(agent)


func _look_at(agent: Node) -> void:
	var core: RefCounted = agent.call(RLContract.RLAgentContract.CORE)
	if _seen.has(core.get_instance_id()):
		return
	_seen[core.get_instance_id()] = true
	var environment := RL.environment_of(agent)
	if environment != null and not environment.match_started.is_connected(cast):
		environment.match_started.connect(cast)
	if ModelFit.is_for(model, core):
		core.set_model_override(model)
		_plays_somebody = true
