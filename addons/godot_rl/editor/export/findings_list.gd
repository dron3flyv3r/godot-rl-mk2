@tool
extends ScrollContainer
## What an export found, one row each: how bad it is, where, what, how to fix it, and a button that shows the file.
## Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const CheckAdvice := preload("res://addons/godot_rl/editor/launcher/check/check_advice.gd")

const NOTHING := "Nothing in this project needs a change."
const FIX_PREFIX := "Fix: "
const MAX_HEIGHT_IN_LINES := 16.0
## The height of a label of one line, its margins included.
const LINE_OF_TEXT := 1.4
const ICONS := {
	RLDiagnostic.RLSeverity.INFO: &"NodeInfo",
	RLDiagnostic.RLSeverity.WARNING: &"NodeWarning",
	RLDiagnostic.RLSeverity.ERROR: &"StatusError",
}

var _context: RLEditorContext
var _rows := VBoxContainer.new()
var _width := 0.0


func _init(context: RLEditorContext) -> void:
	_context = context
	horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_rows.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_rows.minimum_size_changed.connect(_fit)
	add_child(_rows)


## Shows `report` in rows `width` wide. Call it once the list is in the tree: the rows take the theme's icons and colours.
func show_report(report: Array[RLDiagnostic], width: float) -> void:
	_width = width
	for row in _rows.get_children():
		_rows.remove_child(row)
		row.queue_free()
	var last_fix := ""
	for entry in report:
		var fix := CheckAdvice.for_diagnostic(entry) if entry.severity != RLDiagnostic.RLSeverity.INFO else ""
		_rows.add_child(_row(entry, fix if fix != last_fix else ""))
		last_fix = fix
	if report.is_empty():
		_rows.add_child(_text(NOTHING, false))
	_fit()


## `fix` is empty when the row above already said it.
func _row(entry: RLDiagnostic, fix: String) -> Control:
	var row := HBoxContainer.new()
	var icon := TextureRect.new()
	icon.texture = RLTheme.icon_or_null(self, ICONS[entry.severity])
	icon.stretch_mode = TextureRect.STRETCH_KEEP_CENTERED
	icon.custom_minimum_size.y = RLTheme.line_height(self, LINE_OF_TEXT)
	icon.size_flags_vertical = Control.SIZE_SHRINK_BEGIN
	icon.tooltip_text = RLDiagnostic.RLSeverity.find_key(entry.severity).capitalize()
	row.add_child(icon)
	var texts := VBoxContainer.new()
	texts.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	if not entry.path.is_empty():
		var place := Label.new()
		place.text = entry.path.trim_prefix("res://")
		place.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		place.tooltip_text = entry.path
		place.mouse_filter = Control.MOUSE_FILTER_PASS
		place.add_theme_font_override(&"font", RLTheme.mono_font(self))
		texts.add_child(place)
	texts.add_child(_text(entry.message, false))
	if not fix.is_empty():
		texts.add_child(_text(FIX_PREFIX + fix, true))
	row.add_child(texts)
	if entry.path.begins_with("res://"):
		var open := Button.new()
		open.text = "Open"
		open.size_flags_vertical = Control.SIZE_SHRINK_BEGIN
		open.pressed.connect(_context.open_place.bind(entry.path))
		row.add_child(open)
	return row


func _text(text: String, dim: bool) -> Label:
	var label := Label.new()
	label.text = text
	label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	label.custom_minimum_size.x = _width * 0.75
	if dim:
		label.add_theme_color_override(&"font_color", RLTheme.dim_text(self))
	return label


## As tall as its rows, up to a height at which it scrolls.
func _fit() -> void:
	custom_minimum_size.y = minf(_rows.get_combined_minimum_size().y, RLTheme.line_height(self, MAX_HEIGHT_IN_LINES))
