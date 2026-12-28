@tool
extends VBoxContainer
## The charts of the runs shown: a toolbar (ChartToolbar), then one foldable group per RLMetric.RLMetricGroup, in the
## enum's order, in a scroll area. The Episode group leads with the large Episode reward chart: a marker at every lesson
## change and, dotted beside each run's line, its evaluation reward once the run evaluated (the reading a goal checks
## then). Every other metric any shown run wrote is a small chart in its group (found in the metrics files: no chart is
## listed anywhere), or a one-line tile while it has one value in every shown run (a buffer size). With the project's
## chart layout (a ChartLayoutStore), the charts the user added follow the built-in ones in their groups, the toolbar
## has + Chart, and a small chart's menu hides it (LayoutCharts). Every chart shares the axis, the smoothing, the
## raw-values band and the zoom (ChartSync); hovering one shows its values in a tooltip inside it. Preloaded, no
## class_name.

const RLPageScroll := preload("res://addons/godot_rl/editor/ui/page_scroll.gd")
const RLRunSet := preload("res://addons/godot_rl/editor/runs/run_set.gd")
const RLRunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")
const RLChartCard := preload("res://addons/godot_rl/editor/runs/chart_card.gd")
const RLChartToolbar := preload("res://addons/godot_rl/editor/runs/charts/chart_toolbar.gd")
const RLChartGroup := preload("res://addons/godot_rl/editor/runs/charts/chart_group.gd")
const RLConstantTile := preload("res://addons/godot_rl/editor/runs/charts/constant_tile.gd")
const ConstantWatch := preload("res://addons/godot_rl/editor/runs/charts/constant_watch.gd")
const RLChartSync := preload("res://addons/godot_rl/editor/runs/charts/chart_sync.gd")
const RLLayoutCharts := preload("res://addons/godot_rl/editor/runs/charts/layout_charts.gd")
const RLChartLayoutStore := preload("res://addons/godot_rl/editor/runs/chart_layout/chart_layout_store.gd")
const LiveText := preload("res://addons/godot_rl/editor/runs/live/live_text.gd")
const RLChartSeries := preload("res://addons/godot_rl/editor/ui/chart/chart_series.gd")
const RLChartMarker := preload("res://addons/godot_rl/editor/ui/chart/chart_marker.gd")
const RLMetricSeries := preload("res://addons/godot_rl/editor/common/metric_series.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

const BIG_HINT := "mean per episode, smoothed · dashed = lesson change"
## Said when runs are there but the user turned them all off.
const BIG_HINT_NONE := "every run is turned off: click a colour square in the list"
const BIG_HINT_EVALUATED := "mean per episode, smoothed · dotted = evaluation · dashed = lesson change"
## The group the large chart leads.
const BIG_GROUP := RLMetric.RLMetricGroup.EPISODE
## The large chart's height in text lines.
const BIG_CHART_LINES := 14.0
## A companion line's label after its run's name: "run_3 · evaluation".
const COMPANION_LABEL := "%s · evaluation"

var toolbar: RLChartToolbar
var big := RLChartCard.new(_std_metric(RLStd.RLMetrics.EPISODE_REWARD, RLMetric.RLMetricGroup.EPISODE, "Episode reward"),
		"Episode reward", BIG_HINT, _std_metric(RLStd.RLMetrics.EVAL_REWARD, RLMetric.RLMetricGroup.EVALUATION, "Evaluation reward"))
## Metric name -> the small chart of that metric.
var cards := {}
## Metric name -> the tile of a metric with one value.
var tiles := {}
## RLMetric.RLMetricGroup -> its ChartGroup.
var groups := {}
var scroll := RLPageScroll.new()
## The settings and zoom every chart shares.
var sync := RLChartSync.new()
## The charts of the project's layout, or null without a layout store.
var layout: RLLayoutCharts

var _groups_column := VBoxContainer.new()
var _set: RLRunSet
var _store: RLChartLayoutStore
var _editor: RLEditorPort
var _constants := ConstantWatch.new()


## `context`'s editor keeps the user's column count and folded groups; without one they start as their defaults every
## time. `store` is the project's chart layout; without one only the built-in charts show.
func _init(set_: RLRunSet, context: RLEditorContext = null, store: RLChartLayoutStore = null) -> void:
	_set = set_
	_store = store
	_editor = context.editor if context != null else RLEditorPort.new()
	toolbar = RLChartToolbar.new(_editor)
	sync.axis = toolbar.axis()
	sync.smoothing = toolbar.smoothing()
	sync.show_raw = toolbar.raw_values() == RLChartToolbar.RLRawValues.BAND
	toolbar.axis_changed.connect(_on_axis_chosen)
	toolbar.smoothing_changed.connect(_on_smoothing_chosen)
	toolbar.raw_values_changed.connect(_on_raw_values_chosen)
	toolbar.columns_changed.connect(_on_columns_chosen)
	add_child(toolbar)
	scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_groups_column.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	scroll.add_child(_groups_column)
	add_child(scroll)
	for group: RLMetric.RLMetricGroup in RLMetric.RLMetricGroup.values():
		var section := RLChartGroup.new(group, _editor)
		section.set_columns(toolbar.columns())
		groups[group] = section
		_groups_column.add_child(section)
	big.chart_lines = BIG_CHART_LINES
	sync.follow(big.chart)
	(groups[BIG_GROUP] as RLChartGroup).set_lead(big)
	if store != null:
		layout = RLLayoutCharts.new(store, context, _set, sync, groups, self, _hidden_titles)
		toolbar.add_tool(layout.add_menu)
		store.changed.connect(_on_layout_changed)
		layout.rebuild()
	_set.shown_changed.connect(refresh)
	_set.list_changed.connect(refresh)
	_set.points_arrived.connect(refresh)
	refresh()


## The charts as the shown runs and their metrics are now: a chart or a tile for each metric, each chart's series, the
## markers, the groups' counts.
func refresh() -> void:
	var shown := _set.shown_entries()
	var found := _metrics_of(shown)
	for metric_name: StringName in found:
		var series: Array[RLMetricSeries] = found[metric_name]
		var value: Variant = _constants.value_of(series)
		if value == null:
			_update_card(_card_of(series[0].metric), shown)
		else:
			_show_tile(series[0].metric, value)
		if cards.has(metric_name) and value != null:
			cards[metric_name].visible = false
		if tiles.has(metric_name) and value == null:
			tiles[metric_name].visible = false
	for shown_metrics: Dictionary in [cards, tiles]:
		for metric_name: StringName in shown_metrics:
			if not found.has(metric_name):
				shown_metrics[metric_name].visible = false
	_update_card(big, shown)
	big.chart.set_markers(_lesson_markers(shown))
	if shown.is_empty() and not _set.entries.is_empty():
		big.header.hint = BIG_HINT_NONE
	if layout != null:
		layout.show_runs(shown)
	for section: RLChartGroup in groups.values():
		section.recount()


## Every metric's chart: the Episode reward first, then the small ones by group (the layout's charts left out).
func all_cards() -> Array[RLChartCard]:
	var found: Array[RLChartCard] = [big]
	for section in shown_order():
		for card: Control in section.cards.get_children():
			if card is RLChartCard:
				found.append(card)
	return found


func card_for(metric_name: StringName) -> RLChartCard:
	return big if big.charts(metric_name) else cards.get(metric_name)


func group_of(group: RLMetric.RLMetricGroup) -> RLChartGroup:
	return groups[group]


## The groups in the order they are shown.
func shown_order() -> Array[RLChartGroup]:
	var found: Array[RLChartGroup] = []
	for child: RLChartGroup in _groups_column.get_children():
		found.append(child)
	return found


## Metric name -> the non-empty series of that metric in the shown runs (the large chart's metrics left out).
func _metrics_of(shown: Array[RLRunEntry]) -> Dictionary:
	var found := {}
	for entry in shown:
		var reader := entry.metrics()
		for metric in reader.metrics():
			var data := reader.series_of(metric)
			if data.is_empty() or big.charts(metric.name):
				continue
			if not found.has(metric.name):
				found[metric.name] = [] as Array[RLMetricSeries]
			found[metric.name].append(data)
	return found


func _card_of(metric: RLMetric) -> RLChartCard:
	if not cards.has(metric.name):
		var card := RLChartCard.new(metric, metric.label)
		sync.follow(card.chart)
		if layout != null:
			layout.add_hide_menu(card, metric.name)
		cards[metric.name] = card
		(groups[metric.group] as RLChartGroup).add_card(card)
	return cards[metric.name]


func _show_tile(metric: RLMetric, value: float) -> void:
	if not tiles.has(metric.name):
		var tile := RLConstantTile.new(metric)
		tiles[metric.name] = tile
		(groups[metric.group] as RLChartGroup).add_tile(tile)
	tiles[metric.name].show_value(LiveText.metric_value(value, metric.format))
	tiles[metric.name].visible = not _is_hidden(metric.name)


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED and is_inside_tree():
		refresh()


## The card's lines: one per shown run with its metric, then one dotted per shown run with its companion metric (after
## them all, so a run's line keeps its index).
func _update_card(card: RLChartCard, shown: Array[RLRunEntry]) -> void:
	var next: Array[RLChartSeries] = []
	for entry in shown:
		var data := _data_of(entry, card.metric.name)
		if data != null:
			next.append(RLChartSeries.of(entry.name(), RLTheme.run(self, entry.color_index), data))
	var companions := 0
	if card.companion != null:
		for entry in shown:
			var data := _data_of(entry, card.companion.name)
			if data != null:
				next.append(RLChartSeries.of(COMPANION_LABEL % entry.name(), RLTheme.run(self, entry.color_index), data,
						RLChartSeries.RLLine.DOTTED))
				companions += 1
	if card == big:
		card.header.hint = BIG_HINT_EVALUATED if companions > 0 else BIG_HINT
	card.chart.show_series(next)
	card.visible = card == big or (not next.is_empty() and not _is_hidden(card.metric.name))


func _is_hidden(metric_name: StringName) -> bool:
	return _store != null and _store.is_hidden(metric_name)


## The built-in charts the layout hides: metric name -> the title of its chart (or its tile).
func _hidden_titles() -> Dictionary:
	var titles := {}
	for metric_name in _store.layout.hidden:
		if cards.has(metric_name):
			titles[metric_name] = (cards[metric_name] as RLChartCard).header.title
		elif tiles.has(metric_name):
			titles[metric_name] = (tiles[metric_name] as RLConstantTile).metric.label
		else:
			titles[metric_name] = RLMetric.label_of(metric_name)
	return titles


static func _std_metric(metric_name: StringName, group: RLMetric.RLMetricGroup, label: String) -> RLMetric:
	return RLMetric.new(metric_name, group, RLMetric.RLMetricFormat.NUMBER, RLMetric.RLReduce.MEAN, label)


static func _data_of(entry: RLRunEntry, metric_name: StringName) -> RLMetricSeries:
	var data := entry.metrics().series(metric_name)
	return data if data != null and not data.is_empty() else null


func _lesson_markers(shown: Array[RLRunEntry]) -> Array[RLChartMarker]:
	var markers: Array[RLChartMarker] = []
	for entry in shown:
		for change in entry.metrics().lesson_changes():
			markers.append(RLChartMarker.at(change.step, change.time, "lesson %d" % (change.to_lesson + 1)))
	return markers


func _on_axis_chosen(axis: RLMetricSeries.RLAxis) -> void:
	sync.axis = axis


func _on_smoothing_chosen(value: float) -> void:
	sync.smoothing = value


func _on_raw_values_chosen(raw: RLChartToolbar.RLRawValues) -> void:
	sync.show_raw = raw == RLChartToolbar.RLRawValues.BAND


func _on_columns_chosen(columns: int) -> void:
	for section: RLChartGroup in groups.values():
		section.set_columns(columns)


## The layout changed (a chart added, moved, removed or hidden; the file read again): its cards are made again.
func _on_layout_changed() -> void:
	layout.rebuild()
	refresh()
