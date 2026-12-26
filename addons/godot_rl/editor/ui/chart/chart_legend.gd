@tool
extends HFlowContainer
## The names of a chart's lines beside their colours; a click on a colour hides or shows its line. Preloaded, no
## class_name.

const RLChart := preload("res://addons/godot_rl/editor/ui/chart/rl_chart.gd")
const RLChartSeries := preload("res://addons/godot_rl/editor/ui/chart/chart_series.gd")
const RLColorSwatch := preload("res://addons/godot_rl/editor/ui/color_swatch.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

const WIDEST_NAME_LINES := 8.0

var _chart: RLChart


func _init(chart: RLChart) -> void:
	_chart = chart


## Names the lines the chart draws now.
func show_lines() -> void:
	var lines := _chart.series()
	while get_child_count() < lines.size():
		add_child(_entry(get_child_count()))
	for i in get_child_count():
		var entry := get_child(i) as Control
		entry.visible = i < lines.size() and not lines[i].label.is_empty()
		if entry.visible:
			_show_line(entry, lines[i])


func _entry(index: int) -> Control:
	var entry := HBoxContainer.new()
	var swatch := RLColorSwatch.new()
	swatch.toggled.connect(_on_toggled.bind(index))
	entry.add_child(swatch)
	var name_label := Label.new()
	name_label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	name_label.mouse_filter = Control.MOUSE_FILTER_PASS
	name_label.theme_changed.connect(_fit_name.bind(name_label), CONNECT_DEFERRED)
	entry.add_child(name_label)
	return entry


func _show_line(entry: Control, line: RLChartSeries) -> void:
	var swatch := entry.get_child(0) as RLColorSwatch
	swatch.color = line.color
	swatch.shown = line.shown
	swatch.tooltip_text = "Hide or show this line"
	var name_label := entry.get_child(1) as Label
	name_label.text = line.label
	name_label.tooltip_text = line.label
	_fit_name(name_label)


func _fit_name(name_label: Label) -> void:
	name_label.custom_minimum_size.x = minf(RLTheme.label_width(name_label, name_label.text), RLTheme.line_height(self, WIDEST_NAME_LINES))


func _on_toggled(shown: bool, index: int) -> void:
	_chart.series()[index].shown = shown
	_chart.data_changed()


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED and _chart != null:
		show_lines()
