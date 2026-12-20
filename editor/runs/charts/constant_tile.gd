@tool
extends PanelContainer
## A metric that never changes, in one line where its chart would be: "Buffer size · constant · 2,048", drawn like a
## chart card's title bar. When narrow, the title and the word give up their room first (their tooltip holds the whole
## line). Preloaded, no class_name.

const MonoLabel := preload("res://addons/godot_rl/editor/ui/mono_label.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

const CONSTANT := "constant"
const SEPARATOR := " · "

## The metric shown (an RLMetric name).
var metric_name: StringName
var title_label := Label.new()
var constant_label := Label.new()
var value_label := MonoLabel.new()


func _init(metric_name_: StringName, title: String) -> void:
	metric_name = metric_name_
	var row := HBoxContainer.new()
	add_child(row)
	title_label.text = title
	title_label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	constant_label.text = CONSTANT
	for label in [title_label, constant_label]:
		label.tooltip_text = text()
		label.clip_text = true
		label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		label.mouse_filter = Control.MOUSE_FILTER_PASS
		row.add_child(label)
	row.add_child(value_label)


func show_value(value: String) -> void:
	if value_label.text == value:
		return
	value_label.show_text(value)
	title_label.tooltip_text = text()
	constant_label.tooltip_text = text()


## The line as words: "Buffer size · constant · 2,048".
func text() -> String:
	return SEPARATOR.join([title_label.text, constant_label.text, value_label.text])


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		var background := get_theme_stylebox(&"bg", &"EditorInspectorCategory")
		if get_theme_stylebox(&"panel") != background:
			add_theme_stylebox_override(&"panel", background)
		title_label.add_theme_font_override(&"font", RLTheme.bold_font(self))
		constant_label.add_theme_color_override(&"font_color", RLTheme.dim_text(self))
