@tool
class_name RLAgentActionSection
extends RLInspectedAgentSection
## The chosen action of each field: a choice by its label, with the choices the mask forbids beside it
## ("UP (LEFT masked)"), a continuous value as a number. A choice taken although the mask forbids it is drawn as a
## warning.

const RLValueGrid := preload("res://addons/godot_rl/editor/ui/value_grid.gd")
const AgentFormat := preload("res://addons/godot_rl/editor/agent_dock/agent_format.gd")

const FIELD_SEPARATOR := "/"

var grid: RLValueGrid

var _names := PackedStringArray()


func order() -> int:
	return 50


func heading() -> String:
	return "Actions"


func build_body(_context: RLEditorContext) -> Control:
	grid = RLValueGrid.new()
	return grid


func update(state: RLAgentState) -> void:
	if state.action_names != _names:
		grid.clear_rows()
		_names = state.action_names.duplicate()
	for i in mini(state.action_names.size(), state.action_values.size()):
		var field := state.action_names[i]
		var choices := _choices_of(field, state)
		if choices.is_empty():
			grid.set_value(field, AgentFormat.plain(state.action_values[i]))
			grid.set_warning(field, false)
		else:
			_show_choice(field, choices, int(state.action_values[i]), state)


func reset() -> void:
	_names = PackedStringArray()
	if grid != null:
		grid.clear_rows()


## The mask positions of a discrete field: the index of each choice in the mask, in choice order.
func _choices_of(field: String, state: RLAgentState) -> PackedInt32Array:
	var prefix := field + FIELD_SEPARATOR
	var positions := PackedInt32Array()
	for i in state.mask_names.size():
		if state.mask_names[i].begins_with(prefix):
			positions.append(i)
	return positions


func _show_choice(field: String, positions: PackedInt32Array, chosen: int, state: RLAgentState) -> void:
	var prefix := field + FIELD_SEPARATOR
	var masked := PackedStringArray()
	for choice in positions.size():
		var position := positions[choice]
		if position < state.mask.size() and state.mask[position] == 0:
			masked.append(state.mask_names[position].trim_prefix(prefix).to_upper())
	var label := str(chosen)
	var taken_forbidden := false
	if chosen >= 0 and chosen < positions.size():
		label = state.mask_names[positions[chosen]].trim_prefix(prefix).to_upper()
		taken_forbidden = positions[chosen] < state.mask.size() and state.mask[positions[chosen]] == 0
	var text := label if masked.is_empty() else "%s (%s masked)" % [label, ", ".join(masked)]
	grid.set_value(field, text)
	grid.set_warning(field, taken_forbidden)
