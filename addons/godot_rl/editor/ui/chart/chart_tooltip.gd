@tool
extends RefCounted
## The box a chart draws beside the pointer: a dim title, then a row for each ChartHoverRow (a colour square, the label, the
## value right-aligned). Preloaded, no class_name.

const RLChartHoverRow := preload("res://addons/godot_rl/editor/ui/chart/chart_hover_row.gd")
const ChartText := preload("res://addons/godot_rl/editor/ui/chart/chart_text.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

## A row's colour square and the gaps between its columns, in text lines.
const SWATCH_LINES := 0.6
const GAP_LINES := 0.5


## Draws the box right of `at`, or left of it where the control ends, and inside the control:
## a label too long for it is cut short.
static func draw(control: Control, at: Vector2, title: String, rows: Array[RLChartHoverRow]) -> void:
	var line := RLTheme.line_height(control)
	var swatch := line * SWATCH_LINES
	var gap := line * GAP_LINES
	var label_width := 0.0
	var value_width := 0.0
	for row in rows:
		label_width = maxf(label_width, ChartText.width(control, row.label))
		value_width = maxf(value_width, ChartText.width(control, row.value))
	var panel := control.get_theme_stylebox(&"panel", &"TooltipPanel")
	var others := swatch + gap + (gap + value_width if value_width > 0.0 else 0.0) + panel.get_minimum_size().x
	label_width = clampf(label_width, 0.0, maxf(control.size.x - others, 0.0))
	var width := maxf(ChartText.width(control, title), swatch + gap + label_width + (gap + value_width if value_width > 0.0 else 0.0))
	var box := Rect2(Vector2.ZERO, Vector2(width, line * (rows.size() + 1)) + panel.get_minimum_size())
	box.position = Vector2(at.x + gap if at.x + gap + box.size.x <= control.size.x else at.x - gap - box.size.x,
			clampf(at.y, 0.0, maxf(control.size.y - box.size.y, 0.0)))
	box.position.x = maxf(box.position.x, 0.0)
	control.draw_style_box(panel, box)
	var text_color := control.get_theme_color(&"font_color", &"TooltipLabel")
	var origin := box.position + panel.get_offset()
	ChartText.draw(control, origin, title, RLTheme.dim_text(control))
	for k in rows.size():
		var top := origin.y + line * (k + 1)
		control.draw_rect(Rect2(origin.x, top + (line - swatch) * 0.5, swatch, swatch), rows[k].color)
		ChartText.draw(control, Vector2(origin.x + swatch + gap, top), ChartText.fitted(control, rows[k].label, label_width), text_color)
		if not rows[k].value.is_empty():
			ChartText.draw(control, Vector2(origin.x + width - ChartText.width(control, rows[k].value), top), rows[k].value, text_color)
