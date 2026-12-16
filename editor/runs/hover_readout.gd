@tool
extends PanelContainer
## The values under the pointer while it is over a chart: where it is ("at 104k steps"), the chart's title, and a row for
## each run with its colour and the smoothed value there. Shows a hint while the pointer is elsewhere. Rows are made
## once and reused. Preloaded, no class_name.

const ColorSwatch := preload("res://addons/godot_rl/editor/ui/color_swatch.gd")
const ChartMath := preload("res://addons/godot_rl/editor/ui/chart/chart_math.gd")
const ChartSeries := preload("res://addons/godot_rl/editor/ui/chart/chart_series.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

const IDLE_TEXT := "Hover a chart to read its values."

var where_label := Label.new()
var title_label := Label.new()

var _rows := VBoxContainer.new()
## Each row's HBox: [colour swatch, name label, value label].
var _row_boxes: Array[HBoxContainer] = []


func _init() -> void:
	var column := VBoxContainer.new()
	add_child(column)
	column.add_child(where_label)
	column.add_child(title_label)
	column.add_child(_rows)
	show_idle()


## Rows made so far (a pointer over a chart with fewer series hides the rest).
func row_count() -> int:
	return _row_boxes.size()


func shown_rows() -> int:
	return _row_boxes.filter(func(box: HBoxContainer) -> bool: return box.visible).size()


func row_name(index: int) -> String:
	return (_row_boxes[index].get_child(1) as Label).text


func row_value(index: int) -> String:
	return (_row_boxes[index].get_child(2) as Label).text


func row_color(index: int) -> Color:
	return (_row_boxes[index].get_child(0) as ColorSwatch).color


func show_idle() -> void:
	where_label.text = IDLE_TEXT
	title_label.text = ""
	title_label.visible = false
	_show_rows(0)


## `where` ("at 104k steps"), the chart's `title`, and the series that have a value at the pointer.
func show_values(where: String, title: String, series: Array[ChartSeries], values: PackedFloat32Array) -> void:
	where_label.text = where
	title_label.text = title
	title_label.visible = true
	var shown := 0
	for i in series.size():
		if not series[i].shown or is_nan(values[i]):
			continue
		var box := _row(shown)
		(box.get_child(0) as ColorSwatch).color = series[i].color
		(box.get_child(1) as Label).text = series[i].label
		(box.get_child(2) as Label).text = ChartMath.value_label(values[i])
		shown += 1
	_show_rows(shown)


func _row(index: int) -> HBoxContainer:
	while _row_boxes.size() <= index:
		var box := HBoxContainer.new()
		var swatch := ColorSwatch.new()
		swatch.mouse_filter = Control.MOUSE_FILTER_IGNORE
		box.add_child(swatch)
		var name_label := Label.new()
		name_label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		name_label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		box.add_child(name_label)
		box.add_child(Label.new())
		_rows.add_child(box)
		_row_boxes.append(box)
	return _row_boxes[index]


func _show_rows(count: int) -> void:
	for i in _row_boxes.size():
		_row_boxes[i].visible = i < count


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		where_label.add_theme_color_override(&"font_color", RLTheme.dim_text(self))
