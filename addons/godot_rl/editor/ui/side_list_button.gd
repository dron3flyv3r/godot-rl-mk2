@tool
extends Button
## The control of one row of a SideList (a run, a model): its colour square (a run's: click it to show or hide the run in
## the charts), its text and a dim detail ("152k · 1.44" or "42 %"). Clicking elsewhere on the row selects it. The text
## has the room first (a PriorityRow): on a narrow row the detail elides first, down to DETAIL_MIN_EM font sizes, then
## the text, down to the width of a short run name (NAME_MIN_SAMPLE); either keeps its whole text when that is shorter.
## Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const ColorSwatch := preload("res://addons/godot_rl/editor/ui/color_swatch.gd")
const PriorityRow := preload("res://addons/godot_rl/editor/ui/priority_row.gd")

## The narrowest a name gets: a run's short name, "month-day hour:minute".
const NAME_MIN_SAMPLE := "00-00 00:00"
## The narrowest a detail gets, in font sizes: "not used", "42 %" whole, "245.8k · Goal reached" begun.
const DETAIL_MIN_EM := 5.0

## The colour square was clicked: the run is now shown (true) or hidden.
signal shown_changed(shown: bool)

var swatch := ColorSwatch.new()
var name_label := Label.new()
var detail_label := Label.new()

var _texts := PriorityRow.new()


func _init() -> void:
	toggle_mode = true
	theme_type_variation = &"FlatButton"
	_texts.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_texts.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_texts.minimum_size_changed.connect(_fit_content)
	add_child(_texts)
	swatch.toggled.connect(func(shown: bool) -> void: shown_changed.emit(shown))
	_texts.add_child(swatch)
	name_label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	name_label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	name_label.mouse_filter = Control.MOUSE_FILTER_IGNORE
	name_label.theme_changed.connect(_fit_texts, CONNECT_DEFERRED)
	_texts.add_child(name_label)
	detail_label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	detail_label.mouse_filter = Control.MOUSE_FILTER_IGNORE
	detail_label.theme_changed.connect(_fit_texts, CONNECT_DEFERRED)
	_texts.add_child(detail_label)


## Shows `shown` with `detail` beside it and its colour square in `color`.
func set_row(shown: String, color: Color, detail := "") -> void:
	swatch.color = color
	if name_label.text == shown and detail_label.text == detail:
		return
	name_label.text = shown
	detail_label.text = detail
	_fit_texts()
	_texts.queue_sort()


func is_shown() -> bool:
	return swatch.shown


func set_shown(shown: bool) -> void:
	swatch.shown = shown


## Sets the labels' minimum widths, measured in their own theme, again when it changes (deferred: a label's theme_changed
## comes before its theme is read anew).
func _fit_texts() -> void:
	_fit(name_label, RLTheme.label_width(name_label, NAME_MIN_SAMPLE))
	_fit(detail_label, RLTheme.label_width(detail_label, "") + RLTheme.font_size(detail_label) * DETAIL_MIN_EM)


## Gives `label` a minimum width of `least`, or of its whole text when that is narrower.
static func _fit(label: Label, least: float) -> void:
	var width := ceilf(minf(RLTheme.label_width(label, label.text), least))
	if label.custom_minimum_size.x != width:
		label.custom_minimum_size.x = width


## A Button's own minimum size ignores a script's _get_minimum_size, so the row is as large as its content through
## custom_minimum_size.
func _fit_content() -> void:
	custom_minimum_size = get_child(0).get_combined_minimum_size()


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		detail_label.add_theme_color_override(&"font_color", RLTheme.dim_text(self))
