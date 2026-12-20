@tool
extends RefCounted
## Fills the Runs page's side list from its run set: the runs that train now pinned under "Training now", then every
## other run grouped by the scene and behavior it trained. A row has the run's colour square (it shows or hides the run
## in every chart), its name and its steps and final reward (or its progress while it trains); clicking a row chooses
## the run. The rows are made when the runs change and only their text and state change after. Preloaded, no
## class_name.

const RunSet := preload("res://addons/godot_rl/editor/runs/run_set.gd")
const RunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")
const FinishWords := preload("res://addons/godot_rl/editor/common/finish_words.gd")
const SideList := preload("res://addons/godot_rl/editor/ui/side_list.gd")
const SideListRow := preload("res://addons/godot_rl/editor/ui/side_list_row.gd")
const SideListGroup := preload("res://addons/godot_rl/editor/ui/side_list_group.gd")
const ChartMath := preload("res://addons/godot_rl/editor/ui/chart/chart_math.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

const FILTER_PLACEHOLDER := "Filter runs"
const LIVE_TITLE := "Training now"
const UNKNOWN_SCENE := "unknown scene"
const COLLAPSE_TOOLTIP := "Collapse the run list"
const EXPAND_TOOLTIP := "Open the run list"
## "4 runs · 3 in the charts"
const FOOTER := "%d runs · %d in the charts"
const FOOTER_ONE := "1 run · %d in the charts"

var side_list: SideList

var _set: RunSet


func _init(set_: RunSet, side_list_: SideList) -> void:
	_set = set_
	side_list = side_list_
	side_list.filter.placeholder_text = FILTER_PLACEHOLDER
	side_list.collapse_tooltip = COLLAPSE_TOOLTIP
	side_list.expand_tooltip = EXPAND_TOOLTIP
	side_list.row_selected.connect(func(row: SideListRow) -> void: _set.select(row.item))
	side_list.row_toggled.connect(func(row: SideListRow) -> void: _set.set_shown(row.item, row.toggled))
	side_list.theme_applied.connect(_update_rows)
	_set.list_changed.connect(rebuild)
	_set.selection_changed.connect(_update_selection)
	_set.shown_changed.connect(_update_rows)
	_set.live_updated.connect(_update_rows)
	rebuild()


## Makes the rows again from the runs now known.
func rebuild() -> void:
	var groups: Array[SideListGroup] = []
	var live := _set.live_entries()
	if not live.is_empty():
		groups.append(_group(SideListGroup.new(LIVE_TITLE), live))
	var by_group := {}
	for entry in _set.entries:
		if not entry.is_live():
			by_group.get_or_add("%s|%s" % [entry.run.scene, entry.run.behavior], [] as Array[RunEntry]).append(entry)
	for entries: Array[RunEntry] in by_group.values():
		var first := entries[0]
		var title := first.run.scene.get_file() if not first.run.scene.is_empty() else UNKNOWN_SCENE
		groups.append(_group(SideListGroup.new(title, first.run.behavior), entries))
	side_list.set_groups(groups)
	_update_selection()
	_update_footer()


## The row of a run, or null.
func row_of(entry: RunEntry) -> SideListRow:
	return side_list.row_of_item(entry)


func detail_text(entry: RunEntry) -> String:
	var progress := entry.progress()
	if entry.is_live():
		var fraction: Variant = progress.fraction_done()
		return "%d %%" % roundi(float(fraction) * 100.0) if fraction != null else ChartMath.steps_label(float(progress.steps))
	var steps := ChartMath.steps_label(float(progress.steps))
	var ending := entry.state_word()
	if ending == FinishWords.FINISHED and progress.reward != null:
		return "%s · %s" % [steps, ChartMath.value_label(float(progress.reward))]
	return "%s · %s" % [steps, ending]


func _group(group: SideListGroup, entries: Array[RunEntry]) -> SideListGroup:
	for entry in entries:
		var row := SideListRow.new(entry)
		_fill(row, entry)
		group.rows.append(row)
	return group


func _fill(row: SideListRow, entry: RunEntry) -> void:
	row.text = entry.name()
	row.detail = detail_text(entry)
	row.with_swatch(RLTheme.run(side_list, entry.color_index), entry.shown)
	row.keywords = entry.full_name()
	var description := entry.description()
	var algorithm := description.algorithm_label if not description.algorithm_label.is_empty() else "unknown algorithm"
	row.tooltip = "%s\n%s · %s" % [entry.full_name(), algorithm, entry.run.path]


func _update_rows() -> void:
	for row in side_list.rows:
		_fill(row, row.item)
	side_list.refresh_rows()
	_update_footer()


func _update_selection() -> void:
	side_list.select_item(_set.selected)


func _update_footer() -> void:
	var total := _set.entries.size()
	var shown := _set.shown_entries().size()
	side_list.set_footer(FOOTER_ONE % shown if total == 1 else FOOTER % [total, shown])
