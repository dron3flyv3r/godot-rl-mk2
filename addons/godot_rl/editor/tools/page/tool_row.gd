@tool
extends Button
## One tool in the toolbox: its name, where it comes from when it is not the plugin's, and a dim line that says what it does or, for a
## tool that cannot open here (all of it dim), why. It can be chosen all the same: its page says what is missing. Preloaded, no
## class_name.

const RLToolEntry := preload("res://addons/godot_rl/editor/tools/tool_entry.gd")
const RLToneLabel := preload("res://addons/godot_rl/editor/ui/tone_label.gd")

var entry: RLToolEntry
var name_label := RLToneLabel.new()
var source_label := RLToneLabel.new(RLToneLabel.RLTone.DIM)
var line_label := RLToneLabel.new(RLToneLabel.RLTone.DIM)

var _column := VBoxContainer.new()


func _init(entry_: RLToolEntry) -> void:
	toggle_mode = true
	theme_type_variation = &"FlatButton"
	_column.set_anchors_preset(Control.PRESET_FULL_RECT)
	_column.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_column.minimum_size_changed.connect(_fit)
	var top := HBoxContainer.new()
	top.mouse_filter = Control.MOUSE_FILTER_IGNORE
	name_label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	source_label.text_overrun_behavior = TextServer.OVERRUN_NO_TRIMMING
	top.add_child(name_label)
	top.add_child(source_label)
	_column.add_child(top)
	_column.add_child(line_label)
	add_child(_column)
	for label: Label in [name_label, source_label, line_label]:
		label.mouse_filter = Control.MOUSE_FILTER_IGNORE
		label.add_theme_stylebox_override(&"normal", StyleBoxEmpty.new())
	show_entry(entry_)


func show_entry(entry_: RLToolEntry) -> void:
	entry = entry_
	name_label.text = entry.name
	name_label.tone = RLToneLabel.RLTone.NORMAL if entry.missing.is_empty() else RLToneLabel.RLTone.DIM
	source_label.text = entry.source
	source_label.visible = not entry.source.is_empty()
	line_label.text = entry.line()
	line_label.visible = not line_label.text.is_empty()
	tooltip_text = "\n".join([entry.name, entry.summary, entry.missing].filter(func(line: String) -> bool: return not line.is_empty()))


## A Button's own minimum size ignores its children, and they ignore the margins of its box.
func _fit() -> void:
	var box := get_theme_stylebox(&"normal", &"Button")
	custom_minimum_size.y = _column.get_combined_minimum_size().y + box.get_minimum_size().y
	_column.offset_left = box.get_margin(SIDE_LEFT)
	_column.offset_top = box.get_margin(SIDE_TOP)
	_column.offset_right = -box.get_margin(SIDE_RIGHT)
	_column.offset_bottom = -box.get_margin(SIDE_BOTTOM)


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		_fit()
