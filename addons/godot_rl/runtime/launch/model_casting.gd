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
## Agents that also name what they see as the model does; others that fit are left alone then.
var _plays_namesakes := false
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
	var others: Array[RefCounted] = []
	for agent: Node in stepper.agents().duplicate():
		var core := _new_core_of(agent) if agent != null else null
		if core == null or not ModelFit.is_for(model, core):
			continue
		if ModelFit.has_same_names(model, core):
			_plays_namesakes = true
			_play(core)
		else:
			others.append(core)
	if not _plays_namesakes:
		for core in others:
			_play(core)


## The agent's core the first time it is met, then null.
func _new_core_of(agent: Node) -> RefCounted:
	var core: RefCounted = agent.call(RLContract.RLAgentContract.CORE)
	if _seen.has(core.get_instance_id()):
		return null
	_seen[core.get_instance_id()] = true
	var environment := RL.environment_of(agent)
	if environment != null and not environment.match_started.is_connected(cast):
		environment.match_started.connect(cast)
	return core


func _play(core: RefCounted) -> void:
	core.set_model_override(model)
	_plays_somebody = true
