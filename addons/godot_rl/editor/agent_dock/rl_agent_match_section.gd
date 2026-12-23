@tool
class_name RLAgentMatchSection
extends RLInspectedAgentSection
## The match the agent is in: whether it plays, its side, who plays it, whose turn it is, and the other sides. Hidden for an
## agent whose environment has no second side.

const Chip := preload("res://addons/godot_rl/editor/ui/chip.gd")
const ValueGrid := preload("res://addons/godot_rl/editor/ui/value_grid.gd")
const MatchText := preload("res://addons/godot_rl/editor/agent_dock/match_text.gd")
const MatchSideState := preload("res://addons/godot_rl/runtime/debug/records/match_side_state.gd")

const SIDE := "Side"
const PLAYED_BY := "Played by"
const RATING := "Rating"
const TURN := "Turn"

var status_chip: Chip
var own_grid: ValueGrid
var others_grid: ValueGrid


func order() -> int:
	return 15


func heading() -> String:
	return "Match"


func build_body(_context: RLEditorContext) -> Control:
	status_chip = Chip.new()
	status_chip.show_dot = true
	status_chip.size_flags_horizontal = Control.SIZE_SHRINK_BEGIN
	own_grid = ValueGrid.new()
	others_grid = ValueGrid.new()
	var column := VBoxContainer.new()
	for control: Control in [status_chip, own_grid, others_grid]:
		column.add_child(control)
	return column


func reset() -> void:
	if others_grid != null:
		others_grid.clear_rows()


func update(state: AgentState) -> void:
	_root.visible = state.match_.exists
	if not state.match_.exists:
		return
	var side := state.match_.side
	status_chip.set_text(MatchText.status(side.status))
	status_chip.emphasised = side.status == MatchSideState.Status.PLAYING
	own_grid.set_value(SIDE, side.name)
	own_grid.set_value(PLAYED_BY, MatchText.player(side.player))
	var rows := PackedStringArray([SIDE, PLAYED_BY])
	if side.player.rating != null:
		own_grid.set_value(RATING, MatchText.rating(side.player))
		rows.append(RATING)
	if not state.match_.turn.is_empty():
		own_grid.set_value(TURN, state.match_.turn)
		rows.append(TURN)
	own_grid.keep_only(rows)
	var captions := PackedStringArray()
	for other in state.match_.others:
		captions.append("against %s" % other.name)
		others_grid.set_value(captions[-1], MatchText.opponent(other))
	others_grid.keep_only(captions)
