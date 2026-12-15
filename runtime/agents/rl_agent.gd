@tool
class_name RLAgent
extends Node
## A learning agent without a transform. Agent API shared by RLAgent and RLAgent2D; both delegate to
## agent_runtime.gd. The 3D variant is generated from this file later (same body, different base).
## The agent's body is the game's own node: a subclass declares it typed, e.g.
## @onready var body := get_parent() as CharacterBody2D.

const AgentRuntime := preload("res://addons/godot_rl/runtime/agents/agent_runtime.gd")

## How the game says an episode ended. Mirrors GodotRL.Training.EpisodeResult.
enum EpisodeResult { NONE, SUCCESS, FAILURE }
## What the game asked for the open step. Mirrors GodotRL.Agents.EndRequest.
enum EndRequest { NONE, END, INTERRUPT }

@export var behavior: RLBehavior
## Truncate the episode after this many steps; 0 = no limit.
@export_range(0, 100000, 1) var max_steps := 0
## Subtracted every step (source RLStd.Rewards.STEP_PENALTY).
@export_range(0.0, 1.0, 0.0001) var step_penalty := 0.0
## Decide every n physics ticks.
@export_range(1, 100, 1) var decision_period := 1
## Repeat the last actions between decisions.
@export var repeat_actions := true
@export var components: Array[RLAgentComponent] = []

var _runtime := AgentRuntime.new(self)


## Registration with the stepper. A notification, not _ready(), so a subclass's _ready() without
## super() cannot skip it.
func _notification(what: int) -> void:
	if Engine.is_editor_hint():
		return
	if what == NOTIFICATION_ENTER_TREE:
		_runtime.entered_tree()
	elif what == NOTIFICATION_EXIT_TREE:
		_runtime.exited_tree()


## The one protocol member steppers call.
func _rl_core() -> RefCounted:
	_runtime.set_behavior(behavior)
	return _runtime


## Write this step's observations.
func _collect_observations(_obs: RLObservationWriter) -> void:
	pass


## Forbid actions for this step (RLChoice/RLToggle handles).
func _write_action_mask() -> void:
	pass


## Apply the actions the runtime wrote into the agent's RLActionSet.
func _on_actions() -> void:
	pass


## Fill the RLActionSet from input (HEURISTIC mode).
func _heuristic() -> void:
	pass


## After the environment reset and the curriculum draw.
func _on_episode_begin() -> void:
	pass


func _on_episode_ended(_summary: RLEpisodeSummary) -> void:
	pass


func add_reward(amount: float, source: RLRewardSource = null) -> void:
	_runtime.add_reward(amount, source)


## Ends the episode at the end of this step (terminal: no value bootstrap).
func end_episode(result: RLAgent.EpisodeResult = RLAgent.EpisodeResult.NONE) -> void:
	_runtime.end_episode(result)


## Ends the episode without a terminal outcome (time limit, reset): the value bootstraps.
func interrupt() -> void:
	_runtime.interrupt()


func get_episode_steps() -> int:
	return _runtime.episode_steps()


func get_episode_reward() -> float:
	return _runtime.episode_reward()
