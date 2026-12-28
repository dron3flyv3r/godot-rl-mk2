@tool
extends RefCounted
## Fills the Runs page's side list from its run set: the runs that train now pinned under "Training now", then every
## other run grouped by the scene and behavior it trained. A row has the run's colour square (it shows or hides the run
## in every chart), its name and its steps and final reward (or its progress while it trains); clicking a row chooses
## the run. The rows are made when the runs change and only their text and state change after; while the page is not on
## screen nothing changes, and the list catches up when it comes back. Preloaded, no class_name.

const RLRunSet := preload("res://addons/godot_rl/editor/runs/run_set.gd")
const RLRunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")
const RLRunGroup := preload("res://addons/godot_rl/editor/runs/run_group.gd")
const FinishWords := preload("res://addons/godot_rl/editor/common/finish_words.gd")
const RLSideList := preload("res://addons/godot_rl/editor/ui/side_list.gd")
const RLSideListRow := preload("res://addons/godot_rl/editor/ui/side_list_row.gd")
const RLSideListGroup := preload("res://addons/godot_rl/editor/ui/side_list_group.gd")
const ChartMath := preload("res://addons/godot_rl/editor/ui/chart/chart_math.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

const FILTER_PLACEHOLDER := "Filter runs"
const LIVE_TITLE := "Training now"
const COLLAPSE_TOOLTIP := "Collapse the run list"
const EXPAND_TOOLTIP := "Open the run list"
const ALL_OFF_TOOLTIP := "Take every run out of the charts"
const ALL_ON_TOOLTIP := "Show every run of this scene and behavior in the charts"
## "4 runs · 3 in the charts"
const FOOTER := "%d runs · %d in the charts"
const FOOTER_ONE := "1 run · %d in the charts"

var side_list: RLSideList

var _set: RLRunSet
var _active := false
## The runs moved while the page was not on screen.
var _behind := false


func _init(set_: RLRunSet, side_list_: RLSideList) -> void:
	_set = set_
	side_list = side_list_
	side_list.filter.placeholder_text = FILTER_PLACEHOLDER
	side_list.collapse_tooltip = COLLAPSE_TOOLTIP
	side_list.expand_tooltip = EXPAND_TOOLTIP
	side_list.row_selected.connect(func(row: RLSideListRow) -> void: _set.select(row.item))
	side_list.row_toggled.connect(func(row: RLSideListRow) -> void: _set.set_shown(row.item, row.toggled))
	side_list.all_toggled.connect(_set.set_all_shown)
	side_list.theme_applied.connect(_update_rows)
	_set.list_changed.connect(rebuild)
	_set.selection_changed.connect(_update_selection)
	_set.shown_changed.connect(_update_rows)
	_set.live_updated.connect(_on_moved)
	rebuild()


## The page came on screen (true) or left it: the rows follow the runs only while it is, and catch up when it comes back.
func set_active(active: bool) -> void:
	_active = active
	if active and _behind:
		_on_moved()


## Makes the rows again from the runs now known.
func rebuild() -> void:
	var groups: Array[RLSideListGroup] = []
	var live := _set.live_entries()
	if not live.is_empty():
		groups.append(_group(RLSideListGroup.new(LIVE_TITLE), live))
	var run_groups: Array[RLRunGroup] = []
	var members: Array[Array] = []
	for entry in _set.entries:
		if entry.is_live():
			continue
		var index := run_groups.find_custom(func(group: RLRunGroup) -> bool: return group.has(entry.run))
		if index < 0:
			run_groups.append(entry.group())
			members.append([] as Array[RLRunEntry])
			index = run_groups.size() - 1
		members[index].append(entry)
	for i in run_groups.size():
		var entries: Array[RLRunEntry] = members[i]
		groups.append(_group(RLSideListGroup.new(entries[0].scene_label(), run_groups[i].behavior), entries))
	side_list.set_groups(groups)
	_update_selection()
	_update_counts()


## The row of a run, or null.
func row_of(entry: RLRunEntry) -> RLSideListRow:
	return side_list.row_of_item(entry)


func detail_text(entry: RLRunEntry) -> String:
	var progress := entry.progress()
	if entry.is_live():
		return entry.percent_text() if progress.fraction_done() != null else ChartMath.steps_label(float(progress.steps))
	var steps := ChartMath.steps_label(float(progress.steps))
	if FinishWords.is_completed(entry.run) and progress.reward != null:
		return "%s · %s" % [steps, ChartMath.value_label(float(progress.reward))]
	return "%s · %s" % [steps, entry.state_word()]


func _group(group: RLSideListGroup, entries: Array[RLRunEntry]) -> RLSideListGroup:
	for entry in entries:
		var row := RLSideListRow.new(entry)
		_fill(row, entry)
		group.rows.append(row)
	return group


func _fill(row: RLSideListRow, entry: RLRunEntry) -> void:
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
	_update_counts()


func _on_moved() -> void:
	_behind = not _active
	if _active:
		_update_rows()


func _update_selection() -> void:
	side_list.select_item(_set.selected)


func _update_counts() -> void:
	var total := _set.entries.size()
	var shown := _set.shown_entries().size()
	var all := _set.focused_entries().all(func(entry: RLRunEntry) -> bool: return entry.shown)
	if total == 0:
		side_list.hide_all_toggle()
	else:
		side_list.show_all_toggle(shown > 0, shown > 0 and not all, ALL_OFF_TOOLTIP if shown > 0 else ALL_ON_TOOLTIP)
	side_list.set_footer(FOOTER_ONE % shown if total == 1 else FOOTER % [total, shown])
