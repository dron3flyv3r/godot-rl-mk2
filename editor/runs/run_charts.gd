@tool
extends VBoxContainer
## The middle of the Runs page: a bar (the behavior compared, how many runs are shown, Steps / Time, smoothing, the zoom
## hint), the large Episode reward chart with a marker at every lesson change and, dotted beside each run's line, its
## evaluation reward once the run evaluated (the reading a goal checks then), and a grid of smaller charts, one for each
## other metric any shown run has written (found in the metrics files, in the order of their groups: no chart is
## listed anywhere). Every chart shares the axis, the smoothing and the zoom. Preloaded, no class_name.

const RunSet := preload("res://addons/godot_rl/editor/runs/run_set.gd")
const RunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")
const RunText := preload("res://addons/godot_rl/editor/runs/run_text.gd")
const ChartCard := preload("res://addons/godot_rl/editor/runs/chart_card.gd")
const SegmentedControl := preload("res://addons/godot_rl/editor/ui/segmented_control.gd")
const ChartSeries := preload("res://addons/godot_rl/editor/ui/chart/chart_series.gd")
const ChartMarker := preload("res://addons/godot_rl/editor/ui/chart/chart_marker.gd")
const MetricSeries := preload("res://addons/godot_rl/editor/common/metric_series.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

## The pointer is over a chart: that chart's card and each of its series' smoothed value at the pointer.
signal hover_changed(card: ChartCard, values: PackedFloat32Array)
signal hover_ended()

const DEFAULT_SMOOTHING := 0.6
const MAX_SMOOTHING := 0.99
const SMOOTHING_STEP := 0.01
const SLIDER_WIDTH_LINES := 7.0
const SMALL_CHART_COLUMNS := 2
const ZOOM_HINT := "Drag to zoom · double-click resets"
const BIG_HINT := "mean per episode, smoothed · dashed = lesson change"
const BIG_HINT_EVALUATED := "mean per episode, smoothed · dotted = evaluation · dashed = lesson change"
## A companion line's label after its run's name: "run_3 · evaluation".
const COMPANION_LABEL := "%s · evaluation"

var behavior_label := Label.new()
var count_label := Label.new()
var axis_choice := SegmentedControl.new()
var smoothing_slider := HSlider.new()
var smoothing_label := Label.new()
var big := ChartCard.new(RLStd.Metrics.EPISODE_REWARD, "Episode reward", BIG_HINT, RLStd.Metrics.EVAL_REWARD)
## Metric name -> the small chart of that metric.
var cards := {}
var grid := GridContainer.new()

var _set: RunSet
var _syncing_zoom := false
var _dim_labels: Array[Label] = []


func _init(set_: RunSet) -> void:
	_set = set_
	add_child(_build_bar())
	_adopt(big)
	add_child(big)
	var scroll := ScrollContainer.new()
	scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	grid.columns = SMALL_CHART_COLUMNS
	grid.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	scroll.add_child(grid)
	add_child(scroll)
	_set.shown_changed.connect(refresh)
	_set.list_changed.connect(refresh)
	_set.points_arrived.connect(refresh)
	refresh()


## The charts as the shown runs and their metrics are now: cards for new metrics, each card's series, the markers.
func refresh() -> void:
	var shown := _set.shown_entries()
	var found := {}
	for entry in shown:
		for series in _series_of(entry):
			if not big.charts(series.metric.name):
				found[series.metric.name] = series.metric
	var added := false
	for metric_name in found:
		if not cards.has(metric_name):
			cards[metric_name] = _new_card(found[metric_name])
			added = true
	if added:
		_order_cards()
	for card in cards.values():
		_update_card(card, shown)
	_update_card(big, shown)
	big.chart.set_markers(_lesson_markers(shown))
	_update_bar(shown)


## The cards in the order they are shown: the Episode reward first, then the small ones.
func all_cards() -> Array[ChartCard]:
	var found: Array[ChartCard] = [big]
	for child in grid.get_children():
		found.append(child)
	return found


func card_for(metric_name: StringName) -> ChartCard:
	return big if big.charts(metric_name) else cards.get(metric_name)


func _build_bar() -> Control:
	var bar := HBoxContainer.new()
	for label in [behavior_label, count_label]:
		_let_shrink(label)
		bar.add_child(label)
	axis_choice.add_option("Steps")
	axis_choice.add_option("Time")
	axis_choice.selected_changed.connect(_on_axis_chosen)
	bar.add_child(axis_choice)
	var caption := Label.new()
	caption.text = "Smoothing"
	bar.add_child(caption)
	smoothing_slider.min_value = 0.0
	smoothing_slider.max_value = MAX_SMOOTHING
	smoothing_slider.step = SMOOTHING_STEP
	smoothing_slider.value = DEFAULT_SMOOTHING
	smoothing_slider.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	smoothing_slider.value_changed.connect(_on_smoothing_chosen)
	bar.add_child(smoothing_slider)
	smoothing_label.text = "%.2f" % DEFAULT_SMOOTHING
	bar.add_child(smoothing_label)
	var hint := Label.new()
	hint.text = ZOOM_HINT
	hint.tooltip_text = ZOOM_HINT
	hint.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	hint.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	_let_shrink(hint)
	bar.add_child(hint)
	_dim_labels = [count_label, hint]
	return bar


## A label of the bar gives up its width before the page does: it ends in an ellipsis and its tooltip holds the text.
static func _let_shrink(label: Label) -> void:
	label.clip_text = true
	label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	label.mouse_filter = Control.MOUSE_FILTER_PASS


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		smoothing_slider.custom_minimum_size.x = RLTheme.line_height(self, SLIDER_WIDTH_LINES)
		behavior_label.add_theme_font_override(&"font", RLTheme.bold_font(self))
		for label in _dim_labels:
			label.add_theme_color_override(&"font_color", RLTheme.dim_text(self))
		if is_inside_tree():
			refresh()


func _new_card(metric: RLMetric) -> ChartCard:
	var card := ChartCard.new(metric.name, metric.label, RunText.group_label(metric.group))
	card.group = metric.group
	card.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_adopt(card)
	grid.add_child(card)
	return card


## Small charts sit by metric group, then by name.
func _order_cards() -> void:
	var names := cards.keys()
	names.sort_custom(func(a: StringName, b: StringName) -> bool:
		var group_a: int = cards[a].group
		var group_b: int = cards[b].group
		return group_a < group_b or (group_a == group_b and a < b))
	for i in names.size():
		grid.move_child(cards[names[i]], i)


## Makes a card follow the page: its chart's axis and smoothing, the shared zoom and the hover readout.
func _adopt(card: ChartCard) -> void:
	card.chart.axis = _axis()
	card.chart.smoothing = smoothing_slider.value
	card.chart.hovered.connect(func(_x: float, values: PackedFloat32Array) -> void: hover_changed.emit(card, values))
	card.chart.hover_ended.connect(func() -> void: hover_ended.emit())
	card.chart.view_changed.connect(_on_view_changed.bind(card))


## The card's lines: one per shown run with its metric, then one dotted per shown run with its companion metric (after
## them all, so a run's line keeps its index).
func _update_card(card: ChartCard, shown: Array[RunEntry]) -> void:
	var next: Array[ChartSeries] = []
	for entry in shown:
		var data := _data_of(entry, card.metric_name)
		if data != null:
			next.append(ChartSeries.of(entry.name(), RLTheme.run(self, entry.color_index), data))
	var companions := 0
	if not card.companion_name.is_empty():
		for entry in shown:
			var data := _data_of(entry, card.companion_name)
			if data != null:
				next.append(ChartSeries.of(COMPANION_LABEL % entry.name(), RLTheme.run(self, entry.color_index), data,
						ChartSeries.Line.DOTTED))
				companions += 1
	if card == big:
		card.header.hint = BIG_HINT_EVALUATED if companions > 0 else BIG_HINT
	if _same_lines(card.series, next):
		card.data_changed()
	else:
		card.set_series(next)
	card.visible = card == big or not next.is_empty()


static func _same_lines(current: Array[ChartSeries], next: Array[ChartSeries]) -> bool:
	if current.size() != next.size():
		return false
	for i in current.size():
		if current[i].data != next[i].data or current[i].color != next[i].color or current[i].label != next[i].label \
				or current[i].line != next[i].line:
			return false
	return true


static func _data_of(entry: RunEntry, metric_name: StringName) -> MetricSeries:
	var data := entry.metrics().series(metric_name)
	return data if data != null and not data.is_empty() else null


## Every series of a run's metrics with points.
static func _series_of(entry: RunEntry) -> Array[MetricSeries]:
	var found: Array[MetricSeries] = []
	var reader := entry.metrics()
	for metric in reader.metrics():
		var data := reader.series_of(metric)
		if not data.is_empty():
			found.append(data)
	return found


func _lesson_markers(shown: Array[RunEntry]) -> Array[ChartMarker]:
	var markers: Array[ChartMarker] = []
	for entry in shown:
		for change in entry.metrics().lesson_changes():
			markers.append(ChartMarker.at(change.step, change.time, "lesson %d" % (change.to_lesson + 1)))
	return markers


func _update_bar(shown: Array[RunEntry]) -> void:
	behavior_label.text = _set.focus_behavior if not _set.focus_behavior.is_empty() else "No runs yet"
	behavior_label.tooltip_text = behavior_label.text
	count_label.text = "%d run%s shown" % [shown.size(), "" if shown.size() == 1 else "s"]
	count_label.tooltip_text = count_label.text


func _axis() -> MetricSeries.Axis:
	return MetricSeries.Axis.TIME if axis_choice.selected() == 1 else MetricSeries.Axis.STEPS


func _on_axis_chosen(_index: int) -> void:
	for card in all_cards():
		card.chart.axis = _axis()


func _on_smoothing_chosen(value: float) -> void:
	smoothing_label.text = "%.2f" % value
	for card in all_cards():
		card.chart.smoothing = value


func _on_view_changed(low: float, high: float, zoomed: bool, source: ChartCard) -> void:
	if _syncing_zoom:
		return
	_syncing_zoom = true
	for card in all_cards():
		if card != source:
			if zoomed:
				card.chart.set_view(low, high)
			else:
				card.chart.reset_view()
	_syncing_zoom = false
