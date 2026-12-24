@tool
extends VBoxContainer
## The form of an RLMetricChart in the + Chart dialog: a filter field over the list of metrics the shown runs have (a
## check box each: its label, its name dimmed beside it; metrics the chart has that no shown run has are listed too, so
## they can be unticked), Lines or Stacked, and the title (its placeholder the metrics' labels, the title while it is
## left empty). Every change is written into the chart at once and announced with its `changed` signal. Preloaded, no
## class_name.

const RLRunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")
const RLChart := preload("res://addons/godot_rl/editor/ui/chart/rl_chart.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

const FILTER_HINT := "Filter metrics"
const TITLE_CAPTION := "Title"
const STACKING_CAPTION := "Draw"
const STACKING_LABELS := {RLChart.Stacking.LINES: "Lines", RLChart.Stacking.STACKED: "Stacked"}
const LIST_LINES := 12.0
const CAPTION_LINES := 4.0

var chart: RLMetricChart
var filter := LineEdit.new()
var list := Tree.new()
var stacking_choice := OptionButton.new()
var title_field := LineEdit.new()

var _captions: Array[Label] = []
## Metric name -> its label, as the shown runs define them.
var _labels := {}


## The form over `chart_`, offering the metrics `shown` has.
func _init(chart_: RLMetricChart, shown: Array[RLRunEntry]) -> void:
	chart = chart_
	filter.placeholder_text = FILTER_HINT
	filter.clear_button_enabled = true
	filter.text_changed.connect(_apply_filter)
	add_child(filter)
	list.hide_root = true
	list.columns = 2
	list.size_flags_vertical = Control.SIZE_EXPAND_FILL
	list.item_edited.connect(_on_ticked)
	add_child(list)
	_fill_list(shown)
	for stacking: RLChart.Stacking in STACKING_LABELS:
		stacking_choice.add_item(STACKING_LABELS[stacking], stacking)
	stacking_choice.select(stacking_choice.get_item_index(chart.stacking))
	stacking_choice.item_selected.connect(_on_stacking_chosen)
	add_child(_captioned(STACKING_CAPTION, stacking_choice))
	title_field.text = chart.custom_title
	title_field.text_changed.connect(_on_title_typed)
	add_child(_captioned(TITLE_CAPTION, title_field))
	_show_default_title()


## The metric names listed, in order.
func listed() -> Array[StringName]:
	var found: Array[StringName] = []
	for item in list.get_root().get_children():
		found.append(item.get_metadata(0))
	return found


## The list's row of the metric `metric_name`, or null.
func item_of(metric_name: StringName) -> TreeItem:
	for item in list.get_root().get_children():
		if item.get_metadata(0) == metric_name:
			return item
	return null


## Every metric of the shown runs with points, by group, then label; then the chart's metrics none of them has.
func _fill_list(shown: Array[RLRunEntry]) -> void:
	var offered := {}
	for entry in shown:
		var reader := entry.metrics()
		for metric in reader.metrics():
			var data := reader.series_of(metric)
			if not offered.has(metric.name) and data != null and not data.is_empty():
				offered[metric.name] = metric
				_labels[metric.name] = metric.label
	var metrics: Array = offered.values()
	metrics.sort_custom(func(a: RLMetric, b: RLMetric) -> bool:
		return a.group < b.group if a.group != b.group else a.label.naturalnocasecmp_to(b.label) < 0)
	var root := list.create_item()
	for metric: RLMetric in metrics:
		_add_row(root, metric.name, metric.label)
	for metric_name in chart.metrics:
		if not offered.has(metric_name):
			_add_row(root, metric_name, RLMetric.label_of(metric_name))


func _add_row(root: TreeItem, metric_name: StringName, label: String) -> void:
	var item := list.create_item(root)
	item.set_cell_mode(0, TreeItem.CELL_MODE_CHECK)
	item.set_editable(0, true)
	item.set_text(0, label)
	item.set_checked(0, chart.metrics.has(metric_name))
	item.set_metadata(0, metric_name)
	item.set_text(1, String(metric_name))
	item.set_tooltip_text(0, String(metric_name))


func _apply_filter(text: String) -> void:
	for item in list.get_root().get_children():
		item.visible = text.is_empty() or item.get_text(0).containsn(text) or item.get_text(1).containsn(text)


## The ticked metrics, in the list's order, become the chart's.
func _on_ticked() -> void:
	var ticked: Array[StringName] = []
	for item in list.get_root().get_children():
		if item.is_checked(0):
			ticked.append(item.get_metadata(0))
	chart.metrics = ticked
	_show_default_title()
	chart.emit_changed()


func _on_stacking_chosen(index: int) -> void:
	chart.stacking = stacking_choice.get_item_id(index) as RLChart.Stacking
	chart.emit_changed()


func _on_title_typed(text: String) -> void:
	chart.custom_title = text.strip_edges()
	chart.emit_changed()


func _show_default_title() -> void:
	title_field.placeholder_text = chart.default_title(_labels)


func _captioned(text: String, control: Control) -> HBoxContainer:
	var row := HBoxContainer.new()
	var caption := Label.new()
	caption.text = text
	_captions.append(caption)
	row.add_child(caption)
	control.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	row.add_child(control)
	return row


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		list.custom_minimum_size.y = RLTheme.line_height(self, LIST_LINES)
		for caption in _captions:
			caption.custom_minimum_size.x = RLTheme.line_height(self, CAPTION_LINES)
		for item in list.get_root().get_children():
			item.set_custom_color(1, RLTheme.dim_text(self))
