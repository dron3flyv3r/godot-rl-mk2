extends Node
## Puts the players of a launch (RLLaunchRequest.side_players) on the sides they name, in every environment. Works on the
## running agents only, so neither the scene nor a behavior changes. It runs right before the agents' stepper, and again as a match
## starts, for agents the game made in _on_reset(). Preloaded, no class_name.

const AgentStepper := preload("res://addons/godot_rl/runtime/agents/agent_stepper.gd")
const RLSideSeats := preload("res://addons/godot_rl/runtime/launch/side_seats.gd")

## Warning: A side this launch gave a player has no agent for it, so that player does not play.
## Fix: Choose another side in the Play against dialog. A side is a team, or an agent without one; a trained model only plays agents with its behavior.
const NOT_PLAYING := &"launch.side_not_playing"
## Ticks after which a player should have found its side.
const PATIENCE := 60

var players: Array[RLSidePlayer] = []
## Environment id -> its SideSeats.
var _seats := {}
var _ticks := 0


func _init(players_: Array[RLSidePlayer]) -> void:
	name = &"SideCasting"
	players = players_
	process_physics_priority = AgentStepper.PRIORITY - 1


func _physics_process(_delta: float) -> void:
	var environments := {}
	for agent in AgentStepper.current().agents() if AgentStepper.current() != null else []:
		var environment := RL.environment_of(agent) if agent != null else null
		if environment != null:
			environments[environment] = true
	for environment: RLEnvironment in environments:
		if not _seats.has(environment.get_instance_id()):
			var seats := RLSideSeats.new(environment, players)
			_seats[environment.get_instance_id()] = seats
			environment.match_started.connect(seats.cast)
		_seats[environment.get_instance_id()].cast()
	_ticks += 1
	if _ticks == PATIENCE:
		_report_idle_players()


## The players that have played no agent yet.
func idle_players() -> Array[RLSidePlayer]:
	return players.filter(func(player: RLSidePlayer) -> bool:
		return not _seats.values().any(func(seats: RLSideSeats) -> bool: return seats.has_played(player)))


func _report_idle_players() -> void:
	for player in idle_players():
		RLLog.warn_once(NOT_PLAYING, "No agent on side %s is played by %s." % [player.side,
				"your heuristic" if player.is_heuristic() else "a model of " + " + ".join(player.model_paths.keys())], player.side)
