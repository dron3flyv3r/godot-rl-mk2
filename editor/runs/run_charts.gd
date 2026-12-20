@tool
extends VBoxContainer
## The charts of the runs shown: a toolbar (ChartToolbar), then one foldable group per RLMetric.MetricGroup, in the
## enum's order, in a scroll area. The Episode group leads with the large Episode reward chart: a marker at every lesson
## change and, dotted beside each run's line, its evaluation reward once the run evaluated (the reading a goal checks
## then). Every other metric any shown run wrote is a small chart in its group (found in the metrics files: no chart is
## listed anywhere), or a one-line tile while it has one value in every shown run (a buffer size). Every chart shares the
## axis, the smoothing, the raw-values band and the zoom; hovering one shows its values in a tooltip inside it.
## Preloaded, no class_name.

const RunSet := preload("res://addons/godot_rl/editor/runs/run_set.gd")
const RunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")
const ChartCard := preload("res://addons/godot_rl/editor/runs/chart_card.gd")
const ChartToolbar := preload("res://addons/godot_rl/editor/runs/charts/chart_toolbar.gd")
const ChartGroup := preload("res://addons/godot_rl/editor/runs/charts/chart_group.gd")
const ConstantTile := preload("res://addons/godot_rl/editor/runs/charts/constant_tile.gd")
const ConstantWatch := preload("res://addons/godot_rl/editor/runs/charts/constant_watch.gd")
const LiveText := preload("res://addons/godot_rl/editor/runs/live/live_text.gd")
const ChartSeries := preload("res://addons/godot_rl/editor/ui/chart/chart_series.gd")
const ChartMarker := preload("res://addons/godot_rl/editor/ui/chart/chart_marker.gd")
const MetricSeries := preload("res://addons/godot_rl/editor/common/metric_series.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

const BIG_HINT := "mean per episode, smoothed · dashed = lesson change"
const BIG_HINT_EVALUATED := "mean per episode, smoothed · dotted = evaluation · dashed = lesson change"
## The group the large chart leads.
const BIG_GROUP := RLMetric.MetricGroup.EPISODE
## The large chart's height in text lines.
const BIG_CHART_LINES := 14.0
## A companion line's label after its run's name: "run_3 · evaluation".
const COMPANION_LABEL := "%s · evaluation"

var toolbar: ChartToolbar
var big := ChartCard.new(RLStd.Metrics.EPISODE_REWARD, "Episode reward", BIG_HINT, RLStd.Metrics.EVAL_REWARD)
## Metric name -> the small chart of that metric.
var cards := {}
## Metric name -> the tile of a metric with one value.
var tiles := {}
## RLMetric.MetricGroup -> its ChartGroup.
var groups := {}
var scroll := ScrollContainer.new()

var _groups_column := VBoxContainer.new()
var _set: RunSet
var _editor: RLEditorPort
var _constants := ConstantWatch.new()
var _syncing_zoom := false


## `editor` keeps the user's column count and folded groups; without one they start as their defaults every time.
func _init(set_: RunSet, editor: RLEditorPort = null) -> void:
	_set = set_
	_editor = editor if editor != null else RLEditorPort.new()
	toolbar = ChartToolbar.new(_editor)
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
	for group: RLMetric.MetricGroup in RLMetric.MetricGroup.values():
		var section := ChartGroup.new(group, _editor)
		section.set_columns(toolbar.columns())
		groups[group] = section
		_groups_column.add_child(section)
	big.chart_lines = BIG_CHART_LINES
	_adopt(big)
	(groups[BIG_GROUP] as ChartGroup).set_lead(big)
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
		var series: Array[MetricSeries] = found[metric_name]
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
	for section: ChartGroup in groups.values():
		section.recount()


## Every chart: the Episode reward first, then the small ones by group.
func all_cards() -> Array[ChartCard]:
	var found: Array[ChartCard] = [big]
	for section in shown_order():
		for card: ChartCard in section.cards.get_children():
			found.append(card)
	return found


func card_for(metric_name: StringName) -> ChartCard:
	return big if big.charts(metric_name) else cards.get(metric_name)


func group_of(group: RLMetric.MetricGroup) -> ChartGroup:
	return groups[group]


## The groups in the order they are shown.
func shown_order() -> Array[ChartGroup]:
	var found: Array[ChartGroup] = []
	for child: ChartGroup in _groups_column.get_children():
		found.append(child)
	return found


## Metric name -> the non-empty series of that metric in the shown runs (the large chart's metrics left out).
func _metrics_of(shown: Array[RunEntry]) -> Dictionary:
	var found := {}
	for entry in shown:
		var reader := entry.metrics()
		for metric in reader.metrics():
			var data := reader.series_of(metric)
			if data.is_empty() or big.charts(metric.name):
				continue
			if not found.has(metric.name):
				found[metric.name] = [] as Array[MetricSeries]
			found[metric.name].append(data)
	return found


func _card_of(metric: RLMetric) -> ChartCard:
	if not cards.has(metric.name):
		var card := ChartCard.new(metric.name, metric.label)
		card.group = metric.group
		_adopt(card)
		cards[metric.name] = card
		(groups[metric.group] as ChartGroup).add_card(card)
	return cards[metric.name]


func _show_tile(metric: RLMetric, value: float) -> void:
	if not tiles.has(metric.name):
		var tile := ConstantTile.new(metric.name, metric.label)
		tiles[metric.name] = tile
		(groups[metric.group] as ChartGroup).add_tile(tile)
	tiles[metric.name].show_value(LiveText.metric_value(value, metric.format))
	tiles[metric.name].visible = true


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED and is_inside_tree():
		refresh()


## Makes a card follow the toolbar (axis, smoothing, raw values) and the shared zoom.
func _adopt(card: ChartCard) -> void:
	card.chart.axis = toolbar.axis()
	card.chart.smoothing = toolbar.smoothing()
	card.chart.show_raw = toolbar.raw_values() == ChartToolbar.RawValues.BAND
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


func _lesson_markers(shown: Array[RunEntry]) -> Array[ChartMarker]:
	var markers: Array[ChartMarker] = []
	for entry in shown:
		for change in entry.metrics().lesson_changes():
			markers.append(ChartMarker.at(change.step, change.time, "lesson %d" % (change.to_lesson + 1)))
	return markers


func _on_axis_chosen(axis: MetricSeries.Axis) -> void:
	for card in all_cards():
		card.chart.axis = axis


func _on_smoothing_chosen(value: float) -> void:
	for card in all_cards():
		card.chart.smoothing = value


func _on_raw_values_chosen(raw: ChartToolbar.RawValues) -> void:
	for card in all_cards():
		card.chart.show_raw = raw == ChartToolbar.RawValues.BAND


func _on_columns_chosen(columns: int) -> void:
	for section: ChartGroup in groups.values():
		section.set_columns(columns)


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
