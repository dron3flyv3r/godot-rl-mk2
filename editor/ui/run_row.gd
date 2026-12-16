@tool
extends Button
## One run in a run list: its colour square (click it to show or hide the run in the charts), its name, a dim detail
## ("152k · 1.44" or "42 %") and a dot while it trains. Clicking elsewhere on the row selects the run. Preloaded,
## no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const ColorSwatch := preload("res://addons/godot_rl/editor/ui/color_swatch.gd")

## The colour square was clicked: the run is now shown (true) or hidden.
signal shown_changed(shown: bool)

var swatch := ColorSwatch.new()
var name_label := Label.new()
var detail_label := Label.new()
var live_dot := ColorSwatch.new()


func _init() -> void:
	toggle_mode = true
	theme_type_variation = &"FlatButton"
	var row := HBoxContainer.new()
	row.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	row.mouse_filter = Control.MOUSE_FILTER_IGNORE
	row.minimum_size_changed.connect(_fit_content)
	add_child(row)
	swatch.toggled.connect(func(shown: bool) -> void: shown_changed.emit(shown))
	row.add_child(swatch)
	name_label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	name_label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	name_label.mouse_filter = Control.MOUSE_FILTER_IGNORE
	row.add_child(name_label)
	detail_label.mouse_filter = Control.MOUSE_FILTER_IGNORE
	row.add_child(detail_label)
	live_dot.mouse_filter = Control.MOUSE_FILTER_IGNORE
	live_dot.visible = false
	row.add_child(live_dot)


func set_run(run_name: String, color: Color, detail := "") -> void:
	name_label.text = run_name
	swatch.color = color
	if detail_label.text != detail:
		detail_label.text = detail


func set_live(live: bool) -> void:
	live_dot.visible = live


func is_shown() -> bool:
	return swatch.shown


func set_shown(shown: bool) -> void:
	swatch.shown = shown


## A Button's own minimum size ignores a script's _get_minimum_size, so the row is as large as its content through
## custom_minimum_size.
func _fit_content() -> void:
	custom_minimum_size = get_child(0).get_combined_minimum_size()


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		detail_label.add_theme_color_override(&"font_color", RLTheme.dim_text(self))
		live_dot.color = RLTheme.success(self)
