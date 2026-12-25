@tool
class_name RLAgentEpisodeSection
extends RLInspectedAgentSection
## The episode: its number, the step it is at (of the most steps it runs) and the game time it has taken.

const RLStatTile := preload("res://addons/godot_rl/editor/ui/stat_tile.gd")
const AgentFormat := preload("res://addons/godot_rl/editor/agent_dock/agent_format.gd")

var number_tile: RLStatTile
var step_tile: RLStatTile
var time_tile: RLStatTile


func order() -> int:
	return 20


func heading() -> String:
	return "Episode"


func build_body(_context: RLEditorContext) -> Control:
	number_tile = RLStatTile.new("#")
	step_tile = RLStatTile.new("Step")
	time_tile = RLStatTile.new("Time")
	var row := HBoxContainer.new()
	for tile in [number_tile, step_tile, time_tile]:
		row.add_child(tile)
	return row


func update(state: RLAgentState) -> void:
	number_tile.set_value(str(state.episode))
	step_tile.set_value(AgentFormat.step(state.episode_step, state.max_decisions))
	time_tile.set_value(AgentFormat.seconds(state.episode_seconds))
