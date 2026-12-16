@tool
extends VBoxContainer
## The Runs page's list: a filter field, the runs that are training now, then every other run grouped by the scene and
## behavior it trained. A row has the run's colour square (it shows or hides the run in every chart), its name, its steps
## and final reward (or its progress while it trains) and a dot while it trains. Clicking a row chooses the run. The
## rows are made when the runs change and only their text and state change after. Preloaded, no class_name.

const RunSet := preload("res://addons/godot_rl/editor/runs/run_set.gd")
const RunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")
const RunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const RunRow := preload("res://addons/godot_rl/editor/ui/run_row.gd")
const SectionHeader := preload("res://addons/godot_rl/editor/ui/section_header.gd")
const ChartMath := preload("res://addons/godot_rl/editor/ui/chart/chart_math.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

const FILTER_PLACEHOLDER := "Filter runs…"
const LIVE_TITLE := "Training now"
const UNKNOWN_SCENE := "unknown scene"
const HINT := "Click a run to see it. Click its colour square to show or hide it in the charts."
## The list's width in font sizes.
const WIDTH_EM := 20

var filter := LineEdit.new()
var rows: Array[RunRow] = []
var headers: Array[SectionHeader] = []
var hint := Label.new()

var _set: RunSet
var _column := VBoxContainer.new()
var _group := ButtonGroup.new()
var _entries: Array[RunEntry] = []
## Each header's rows, by the header.
var _rows_of_header := {}


func _init(set_: RunSet) -> void:
	_set = set_
	filter.placeholder_text = FILTER_PLACEHOLDER
	filter.clear_button_enabled = true
	filter.text_changed.connect(func(_text: String) -> void: _apply_filter())
	add_child(filter)
	var scroll := ScrollContainer.new()
	scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_column.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	scroll.add_child(_column)
	add_child(scroll)
	hint.text = HINT
	hint.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	add_child(hint)
	_set.list_changed.connect(rebuild)
	_set.selection_changed.connect(_update_selection)
	_set.shown_changed.connect(_update_shown)
	_set.live_updated.connect(_update_details)
	rebuild()


## Makes the rows again from the runs now known.
func rebuild() -> void:
	for child in _column.get_children():
		_column.remove_child(child)
		child.queue_free()
	rows.clear()
	headers.clear()
	_entries.clear()
	_rows_of_header.clear()
	var live := _set.live_entries()
	if not live.is_empty():
		_add_group(SectionHeader.new(LIVE_TITLE), live)
	var by_group := {}
	for entry in _set.entries:
		if not entry.is_live():
			by_group.get_or_add("%s|%s" % [entry.run.scene, entry.run.behavior], [] as Array[RunEntry]).append(entry)
	for group in by_group.values():
		var first: RunEntry = group[0]
		var header := SectionHeader.new(first.run.scene.get_file() if not first.run.scene.is_empty() else UNKNOWN_SCENE)
		header.hint = first.run.behavior
		_add_group(header, group)
	_update_selection()
	_apply_filter()


## The row of a run, or null.
func row_of(entry: RunEntry) -> RunRow:
	var index := _entries.find(entry)
	return rows[index] if index >= 0 else null


func detail_text(entry: RunEntry) -> String:
	var progress := entry.progress()
	if entry.is_live():
		var fraction: Variant = progress.fraction_done()
		return "%d %%" % roundi(float(fraction) * 100.0) if fraction != null else ChartMath.steps_label(float(progress.steps))
	var steps := ChartMath.steps_label(float(progress.steps))
	if entry.run.status == RunFolder.RunStatus.FINISHED and progress.reward != null:
		return "%s · %s" % [steps, ChartMath.value_label(float(progress.reward))]
	return "%s · %s" % [steps, "interrupted" if entry.is_interrupted() else String(RunFolder.RunStatus.find_key(entry.run.status)).to_lower()]


func _add_group(header: SectionHeader, entries: Array[RunEntry]) -> void:
	_column.add_child(header)
	headers.append(header)
	var group_rows: Array[RunRow] = []
	for entry in entries:
		var row := RunRow.new()
		row.button_group = _group
		row.set_run(entry.name(), RLTheme.run(self, entry.color_index), detail_text(entry))
		row.set_live(entry.is_live())
		row.set_shown(entry.shown)
		row.tooltip_text = _tooltip(entry)
		row.toggled.connect(func(on: bool) -> void:
			if on:
				_set.select(entry))
		row.shown_changed.connect(func(shown: bool) -> void: _set.set_shown(entry, shown))
		_column.add_child(row)
		rows.append(row)
		_entries.append(entry)
		group_rows.append(row)
	_rows_of_header[header] = group_rows


func _tooltip(entry: RunEntry) -> String:
	var description := entry.description()
	return "%s\n%s · %s" % [entry.full_name(), description.algorithm_label if not description.algorithm_label.is_empty() else "unknown algorithm", entry.run.path]


func _update_selection() -> void:
	for i in rows.size():
		rows[i].set_pressed_no_signal(_entries[i] == _set.selected)


func _update_shown() -> void:
	for i in rows.size():
		rows[i].set_shown(_entries[i].shown)


func _update_details() -> void:
	for i in rows.size():
		if _entries[i].run.is_running():
			rows[i].set_run(_entries[i].name(), RLTheme.run(self, _entries[i].color_index), detail_text(_entries[i]))


func _apply_filter() -> void:
	var needle := filter.text.strip_edges().to_lower()
	for header in headers:
		var any := false
		for row in _rows_of_header[header]:
			var entry := _entries[rows.find(row)]
			row.visible = needle.is_empty() or _matches(entry, needle)
			any = any or row.visible
		header.visible = any


static func _matches(entry: RunEntry, needle: String) -> bool:
	return entry.full_name().to_lower().contains(needle) or entry.run.behavior.to_lower().contains(needle) \
			or entry.run.scene.get_file().to_lower().contains(needle)


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		custom_minimum_size.x = RLTheme.font_size(self) * WIDTH_EM
		hint.add_theme_color_override(&"font_color", RLTheme.dim_text(self))
		if is_inside_tree():
			for i in rows.size():
				rows[i].set_run(_entries[i].name(), RLTheme.run(self, _entries[i].color_index), rows[i].detail_label.text)
