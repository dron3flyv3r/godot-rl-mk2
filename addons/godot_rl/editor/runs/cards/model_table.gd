@tool
extends GridContainer
## The table of the Models card: a dim header row (Kind, File, Reward) over one row per model file or checkpoint, each
## ending in its actions (an ActionBar). The file name ends in an ellipsis when there is no room; its tooltip holds the whole
## path. Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const RLMonoLabel := preload("res://addons/godot_rl/editor/ui/mono_label.gd")

enum RLColumn { KIND, FILE, REWARD, ACTIONS }

const HEADERS := {RLColumn.KIND: "Kind", RLColumn.FILE: "File", RLColumn.REWARD: "Reward", RLColumn.ACTIONS: ""}


func _init() -> void:
	columns = RLColumn.size()
	for column: RLColumn in RLColumn.values():
		var label := Label.new()
		label.text = HEADERS[column]
		add_child(label)


## Adds a row ending in `actions`.
func add_row(kind: String, file: String, file_tooltip: String, reward: String, actions: Control) -> void:
	var kind_label := Label.new()
	kind_label.text = kind
	add_child(kind_label)
	var file_label := Label.new()
	file_label.text = file
	file_label.tooltip_text = file_tooltip
	file_label.mouse_filter = Control.MOUSE_FILTER_PASS
	file_label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	file_label.clip_text = true
	file_label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	add_child(file_label)
	var reward_label := RLMonoLabel.new()
	reward_label.text = reward
	add_child(reward_label)
	actions.size_flags_horizontal = Control.SIZE_SHRINK_END
	add_child(actions)


## Removes every row; the header stays.
func clear_rows() -> void:
	for i in range(get_child_count() - 1, columns - 1, -1):
		var child := get_child(i)
		remove_child(child)
		child.queue_free()


func row_count() -> int:
	@warning_ignore("integer_division")
	return get_child_count() / columns - 1


## The text of a cell (row 0 is the first row under the header).
func cell(row: int, column: RLColumn) -> String:
	return (get_child((row + 1) * columns + column) as Label).text


## Changes the text of a cell of a row.
func set_cell(row: int, column: RLColumn, text: String) -> void:
	var label := get_child((row + 1) * columns + column) as Label
	if label.text != text:
		label.text = text


## The buttons a row shows now, in order.
func buttons_of(row: int) -> Array[Button]:
	var found: Array[Button] = []
	for child in get_child((row + 1) * columns + RLColumn.ACTIONS).get_children():
		if child is Button and child.visible:
			found.append(child)
	return found


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		var dim := RLTheme.dim_text(self)
		for column in columns:
			var header := get_child(column) as Label
			if not header.has_theme_color_override(&"font_color") or header.get_theme_color(&"font_color") != dim:
				header.add_theme_color_override(&"font_color", dim)
