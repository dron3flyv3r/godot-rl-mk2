@tool
extends RefCounted
## The words of the Agent dock's Match section. Preloaded, no class_name.

const RLMatchSideState := preload("res://addons/godot_rl/runtime/debug/records/match_side_state.gd")
const RLSidePlayerState := preload("res://addons/godot_rl/runtime/debug/records/side_player_state.gd")
const RunText := preload("res://addons/godot_rl/editor/runs/run_text.gd")
const ChartMath := preload("res://addons/godot_rl/editor/ui/chart/chart_math.gd")
const RLKind := RLSidePlayerState.RLKind
const RLStatus := RLMatchSideState.RLStatus

const STATUS := {
	RLStatus.PLAYING: "Playing",
	RLStatus.PAUSED: "Paused",
	RLStatus.WAITS_FOR_TURN: "Waits for its turn",
	RLStatus.SITS_OUT: "Sits out",
	RLStatus.DONE: "Done, waits for the next match",
	RLStatus.JOINING: "Joining",
}


static func status(status_: RLStatus) -> String:
	return STATUS[status_]


## "newest version, learning", "v8, saved at 400k", "player_hard.rlmodel".
static func player(player_: RLSidePlayerState) -> String:
	match player_.kind:
		RLKind.NEWEST:
			return "newest version, learning"
		RLKind.SAVED:
			return "v%d, saved at %s" % [player_.version, ChartMath.steps_label(player_.step)] if player_.step > 0 else "v%d" % player_.version
		_:
			return _short(player_)


static func rating(player_: RLSidePlayerState) -> String:
	return RunText.count(roundi(player_.rating)) if player_.rating != null else ""


## "v8 · 1,407"; without a rating what the side does: "paused".
static func opponent(side: RLMatchSideState) -> String:
	var state := status(side.status).to_lower()
	if side.player.rating == null:
		return state
	var text := "%s · %s" % [_short(side.player), rating(side.player)]
	return text if side.status == RLStatus.PLAYING else "%s · %s" % [text, state]


static func _short(player_: RLSidePlayerState) -> String:
	match player_.kind:
		RLKind.NEWEST:
			return "newest"
		RLKind.SAVED:
			return "v%d" % player_.version
		RLKind.HEURISTIC:
			return "your _heuristic()"
		RLKind.RANDOM:
			return "random actions"
		_:
			return player_.name if not player_.name.is_empty() else "a model"
