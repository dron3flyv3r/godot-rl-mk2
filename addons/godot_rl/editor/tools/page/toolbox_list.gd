@tool
extends VBoxContainer
## The toolbox: a search field over the tools by group, and under them what is wrong with tools that were left out. The rows are made
## again only when there are other tools. Preloaded, no class_name.

const RLToolbox := preload("res://addons/godot_rl/editor/tools/toolbox.gd")
const RLToolEntry := preload("res://addons/godot_rl/editor/tools/tool_entry.gd")
const RLToolRow := preload("res://addons/godot_rl/editor/tools/page/tool_row.gd")
const RLProblemLines := preload("res://addons/godot_rl/editor/tools/page/problem_lines.gd")
const RLToneLabel := preload("res://addons/godot_rl/editor/ui/tone_label.gd")

signal tool_chosen(tool_id: String)

const SEARCH := "Search tools"
const NO_MATCH := "No tool matches this search."
const NO_TOOLS := "There are no tools."

var search := LineEdit.new()
var rows: Array[RLToolRow] = []
## Group id -> its heading.
var headings: Dictionary[String, RLToneLabel] = {}
var empty_label := RLToneLabel.new(RLToneLabel.RLTone.DIM, true)
var problems := RLProblemLines.new(true)

var _scroll := ScrollContainer.new()
var _rows := VBoxContainer.new()
var _button_group := ButtonGroup.new()
var _shown := []


func _init() -> void:
	size_flags_vertical = Control.SIZE_EXPAND_FILL
	search.placeholder_text = SEARCH
	search.clear_button_enabled = true
	search.text_changed.connect(func(_text: String) -> void: _apply_search())
	add_child(search)
	_scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL
	_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	var column := VBoxContainer.new()
	column.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	column.add_child(_rows)
	column.add_child(empty_label)
	column.add_child(problems)
	_scroll.add_child(column)
	add_child(_scroll)


func show_toolbox(toolbox: RLToolbox) -> void:
	var next := toolbox.tools.map(func(entry: RLToolEntry) -> Array: return [entry.id, entry.group, entry.group_label])
	if next != _shown:
		_shown = next
		_rebuild(toolbox.tools)
	for i in rows.size():
		rows[i].show_entry(toolbox.tools[i])
	problems.show_problems(toolbox.problems)
	_apply_search()


## Marks the row of the open tool and scrolls to it when it was another's, without telling anyone.
func select(tool_id: String) -> void:
	var chosen := row_of(tool_id)
	if chosen != null and not chosen.button_pressed:
		_scroll_to_open_tool()
	for row in rows:
		row.set_pressed_no_signal(row.entry.id == tool_id)


func row_of(tool_id: String) -> RLToolRow:
	for row in rows:
		if row.entry.id == tool_id:
			return row
	return null


func _rebuild(tools: Array[RLToolEntry]) -> void:
	for child in _rows.get_children():
		_rows.remove_child(child)
		child.queue_free()
	rows.clear()
	headings.clear()
	for entry in tools:
		if not headings.has(entry.group):
			var heading := RLToneLabel.new(RLToneLabel.RLTone.DIM)
			heading.say(entry.group_label)
			headings[entry.group] = heading
			_rows.add_child(heading)
		var row := RLToolRow.new(entry)
		row.button_group = _button_group
		row.pressed.connect(func() -> void: tool_chosen.emit(row.entry.id))
		rows.append(row)
		_rows.add_child(row)


## In the next frame, when the rows have their places.
func _scroll_to_open_tool() -> void:
	if is_inside_tree() and not get_tree().process_frame.is_connected(_show_pressed_row):
		get_tree().process_frame.connect(_show_pressed_row, CONNECT_ONE_SHOT)


func _show_pressed_row() -> void:
	for row in rows:
		if row.button_pressed and row.is_visible_in_tree():
			_scroll.ensure_control_visible(row)


func _apply_search() -> void:
	var groups := {}
	for row in rows:
		row.visible = row.entry.matches(search.text)
		if row.visible:
			groups[row.entry.group] = true
	for group in headings:
		headings[group].visible = groups.has(group)
	empty_label.say("" if not groups.is_empty() else NO_TOOLS if rows.is_empty() else NO_MATCH)
