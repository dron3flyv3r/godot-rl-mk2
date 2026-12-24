@tool
extends FoldableContainer
## One metric group of the Charts tab (Episode, Learning, ...): a header that folds it and says how many charts it
## holds, over an optional large chart (the lead), the group's small charts in rows of set_columns() (the built-in ones
## sorted by metric name, then the charts of the project's layout in layout order), then its constant metrics as
## one-line tiles in rows of the same count, sorted by metric name. A group with nothing to show is
## hidden. Whether it is folded is the user's choice, kept for the project per group. Preloaded, no class_name.

const RunText := preload("res://addons/godot_rl/editor/runs/run_text.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const RLChartCard := preload("res://addons/godot_rl/editor/runs/chart_card.gd")
const RLConstantTile := preload("res://addons/godot_rl/editor/runs/charts/constant_tile.gd")
const RLLayoutCard := preload("res://addons/godot_rl/editor/runs/charts/layout_card.gd")

## Per metric group, whether the user folded it ("charts/folded/episode").
static var FOLDED := _folded_keys()

var group: RLMetric.RLMetricGroup
var count_label := Label.new()
## The small charts (ChartCard, then LayoutCard) and the constant tiles (ConstantTile).
var cards := GridContainer.new()
var tiles := GridContainer.new()

var _editor: RLEditorPort
var _body := VBoxContainer.new()
var _lead: Control


func _init(group_: RLMetric.RLMetricGroup, editor: RLEditorPort) -> void:
	group = group_
	_editor = editor
	title = RunText.group_label(group)
	folded = bool(_editor.project_state(FOLDED[group]))
	add_title_bar_control(count_label)
	add_child(_body)
	for grid in [cards, tiles]:
		grid.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		_body.add_child(grid)
	folding_changed.connect(func(now_folded: bool) -> void: _editor.set_project_state(FOLDED[group], now_folded))


static func _folded_keys() -> Dictionary:
	var keys := {}
	for each: RLMetric.RLMetricGroup in RLMetric.RLMetricGroup.values():
		var key_name := String(RLMetric.RLMetricGroup.find_key(each)).to_lower()
		keys[each] = RLUiStateKey.new(StringName("charts/folded/" + key_name), false)
	return keys


## The large chart at the top of the group.
func set_lead(lead: Control) -> void:
	_lead = lead
	_body.add_child(lead)
	_body.move_child(lead, 0)


func add_card(card: RLChartCard) -> void:
	_add_sorted(cards, card, card.metric)


## A chart of the project's layout, after every chart there is.
func add_layout_card(card: RLLayoutCard) -> void:
	card.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	cards.add_child(card)


func add_tile(tile: RLConstantTile) -> void:
	_add_sorted(tiles, tile, tile.metric)


func set_columns(columns: int) -> void:
	cards.columns = columns
	tiles.columns = columns


## The charts and tiles shown (the lead included).
func chart_count() -> int:
	var count := 1 if _lead != null and _lead.visible else 0
	for grid in [cards, tiles]:
		for child: Control in grid.get_children():
			count += 1 if child.visible else 0
	return count


## Counts what the group shows again: its header's count, and the group hidden while it shows nothing.
func recount() -> void:
	var count := chart_count()
	var text := "%d chart%s" % [count, "" if count == 1 else "s"]
	if count_label.text != text:
		count_label.text = text
	visible = count > 0


## Puts `control` among the grid's metric charts or tiles by metric name (before the layout's charts).
static func _add_sorted(grid: GridContainer, control: Control, metric: RLMetric) -> void:
	control.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	grid.add_child(control)
	var at := 0
	for child: Control in grid.get_children():
		if child != control and not child is RLLayoutCard and String(_metric_of(child).name) < String(metric.name):
			at += 1
	grid.move_child(control, at)


static func _metric_of(child: Control) -> RLMetric:
	return (child as RLChartCard).metric if child is RLChartCard else (child as RLConstantTile).metric


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		count_label.add_theme_color_override(&"font_color", RLTheme.dim_text(self))
