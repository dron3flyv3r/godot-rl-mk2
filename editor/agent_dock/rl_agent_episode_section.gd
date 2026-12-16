@tool
class_name RLAgentEpisodeSection
extends RLInspectedAgentSection
## The episode: its number, the step it is at (of the most steps it runs) and the game time it has taken.

const StatTile := preload("res://addons/godot_rl/editor/ui/stat_tile.gd")
const AgentFormat := preload("res://addons/godot_rl/editor/agent_dock/agent_format.gd")

var number_tile: StatTile
var step_tile: StatTile
var time_tile: StatTile


func order() -> int:
	return 20


func heading() -> String:
	return "Episode"


func build_body(_context: RLEditorContext) -> Control:
	number_tile = StatTile.new("#")
	step_tile = StatTile.new("Step")
	time_tile = StatTile.new("Time")
	var row := HBoxContainer.new()
	for tile in [number_tile, step_tile, time_tile]:
		row.add_child(tile)
	return row


func update(state: AgentState) -> void:
	number_tile.set_value(str(state.episode))
	step_tile.set_value(AgentFormat.step(state.episode_step, state.max_steps))
	time_tile.set_value(AgentFormat.seconds(state.episode_seconds))
