@tool
extends VBoxContainer
## A card of the Charts tab: a title bar (the title, cut short on a narrow card with the whole of it in its tooltip; an
## optional hint beside it; an optional ⋯ menu at its end) over a body as tall as `chart_lines` text lines. A metric's
## chart (ChartCard) and a chart of the project's layout (LayoutCard) are both one. Preloaded, no class_name.

const RLSectionHeader := preload("res://addons/godot_rl/editor/ui/section_header.gd")
const RLCardMenu := preload("res://addons/godot_rl/editor/runs/charts/card_menu.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

## A small chart's height in text lines.
const CHART_LINES := 9.0

## The body's height in text lines.
var chart_lines := CHART_LINES
var header: RLSectionHeader
## The card's ⋯ menu, or null without one.
var menu: RLCardMenu
var body: Control


func _init(title_: String, hint := "") -> void:
	header = RLSectionHeader.new()
	header.hint = hint
	var title_label := header.title_label()
	title_label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	title_label.clip_text = true
	title_label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	title_label.mouse_filter = Control.MOUSE_FILTER_PASS
	set_title(title_)
	add_child(header)


func set_title(text: String) -> void:
	if header.title != text:
		header.title = text
		header.title_label().tooltip_text = text


func set_body(body_: Control) -> void:
	body = body_
	body.size_flags_vertical = Control.SIZE_EXPAND_FILL
	add_child(body)


## Gives the card its ⋯ menu.
func set_menu(menu_: RLCardMenu) -> void:
	menu = menu_
	header.add_tool(menu)


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED and body != null:
		var height := RLTheme.line_height(self, chart_lines)
		if body.custom_minimum_size.y != height:
			body.custom_minimum_size.y = height
