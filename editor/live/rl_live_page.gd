@tool
class_name RLLivePage
extends RLScreenPage
## The Live page of the GodotRL screen: the run that trains now, launched from the editor or played with an Academy. A
## list at its side has its sessions (one per behavior); beside it a header names the chosen session and steers it (Pause
## or Continue, Stop, Show in Runs) and the page's content is every RLLiveSection found, each in its place (a strip above, the
## large area, the column beside it). The page follows the hub's training reports and, while shown, reads what the run
## wrote to its metrics file once a second. While nothing trains it shows an empty state with a Train button.

const LiveRun := preload("res://addons/godot_rl/editor/live/live_run.gd")
const LiveHeader := preload("res://addons/godot_rl/editor/live/live_header.gd")
const LiveEmptyState := preload("res://addons/godot_rl/editor/live/live_empty_state.gd")
const LiveSessionList := preload("res://addons/godot_rl/editor/live/live_session_list.gd")
const LauncherEntries := preload("res://addons/godot_rl/editor/shell/launcher_entries.gd")
const LauncherStatus := preload("res://addons/godot_rl/editor/common/launcher_status.gd")
const SectionHeader := preload("res://addons/godot_rl/editor/ui/section_header.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const ViewCatalog := preload("res://addons/godot_rl/editor/shell/view_catalog.gd")
const SideList := preload("res://addons/godot_rl/editor/ui/side_list.gd")

## Seconds between two reads of the run's metrics file.
const POLL_SECONDS := 1.0
## The width of the column beside the charts, in text lines.
const SIDE_LINES := 18.0
## The launcher states in which a status has a run to show (a scene check has none).
const RUN_STATES: Array[LauncherStatus.LauncherState] = [LauncherStatus.LauncherState.TRAINING,
		LauncherStatus.LauncherState.FINISHED, LauncherStatus.LauncherState.PROBLEM]

var header: LiveHeader
var empty: LiveEmptyState
var list: LiveSessionList
var sections: Array[RLLiveSection] = []
## The behavior of the session shown; empty until one is chosen.
var selected := ""
## Made with the page's controls: a page that is found but never built owns no node.
var poll_timer: Timer

var _context: RLEditorContext
var _body: VBoxContainer
var _frames: Array[Control] = []
var _train_entry: RLLauncherEntry
var _is_shown := false


func title() -> String:
	return "Live"


func order() -> int:
	return 30


func icon_name() -> StringName:
	return &"Play"


func build(context: RLEditorContext) -> Control:
	_context = context
	list = LiveSessionList.new()
	list.chosen.connect(choose)
	header = LiveHeader.new()
	empty = LiveEmptyState.new()
	var page := VBoxContainer.new()
	empty.train_requested.connect(_train)
	page.add_child(empty)
	_body = VBoxContainer.new()
	_body.size_flags_vertical = Control.SIZE_EXPAND_FILL
	header.pause_requested.connect(_pause)
	header.stop_requested.connect(func() -> void: context.hub.stop())
	header.runs_requested.connect(_show_in_runs)
	_body.add_child(header)
	_body.add_child(_build_sections(context))
	page.add_child(_body)
	poll_timer = Timer.new()
	poll_timer.wait_time = POLL_SECONDS
	poll_timer.timeout.connect(poll)
	page.add_child(poll_timer)
	_train_entry = LauncherEntries.default_of(context)
	context.hub.message_received.connect(_on_message)
	context.hub.launch_changed.connect(_on_launch_changed)
	context.scene_to_train_changed.connect(_on_launch_changed)
	refresh()
	var area := HBoxContainer.new()
	list.theme_changed.connect(func() -> void: list.custom_minimum_size.x = RLTheme.font_size(list) * SideList.OPEN_WIDTH_EM)
	area.add_child(list)
	page.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	area.add_child(page)
	return area


func shown() -> void:
	_is_shown = true
	refresh()
	poll_timer.start()


func hidden() -> void:
	_is_shown = false
	poll_timer.stop()


## Chooses the session of `behavior`.
func choose(behavior: String) -> void:
	selected = behavior
	refresh()


## Shows what the launcher reports now: the sessions in the list, the chosen one in the header and every section.
func refresh() -> void:
	var runs := _runs()
	var run := _chosen(runs)
	_context.runs.catch_up(_folders(runs))
	list.set_runs(runs, selected, _context.runs)
	empty.visible = run == null
	_body.visible = run != null
	if run == null:
		_show_empty()
		return
	header.show_run(run)
	for i in sections.size():
		var relevant := sections[i].is_relevant(run)
		_frames[i].visible = relevant
		if relevant:
			sections[i].show_run(run)


## Reads what the run wrote since, in every section that does.
func poll() -> void:
	if _body.visible:
		for section in sections:
			section.poll()


## The section of script `script`, or null.
func section_of(script: Script) -> RLLiveSection:
	for section in sections:
		if section.get_script() == script:
			return section
	return null


func _build_sections(context: RLEditorContext) -> Control:
	var places := {}
	for place in RLLiveSection.Place.values():
		var box := VBoxContainer.new()
		box.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		places[place] = box
	for view in ViewCatalog.create(RLLiveSection, context):
		var section: RLLiveSection = view
		sections.append(section)
		var frame := _frame(section, context)
		_frames.append(frame)
		places[section.place()].add_child(frame)
	var side_scroll := ScrollContainer.new()
	side_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	side_scroll.theme_changed.connect(_fit_side.bind(side_scroll))
	side_scroll.add_child(places[RLLiveSection.Place.SIDE])
	var split := HSplitContainer.new()
	split.size_flags_vertical = Control.SIZE_EXPAND_FILL
	places[RLLiveSection.Place.MAIN].size_flags_vertical = Control.SIZE_EXPAND_FILL
	split.add_child(places[RLLiveSection.Place.MAIN])
	split.add_child(side_scroll)
	var area := VBoxContainer.new()
	area.size_flags_vertical = Control.SIZE_EXPAND_FILL
	area.add_child(places[RLLiveSection.Place.TOP])
	area.add_child(split)
	return area


func _fit_side(side: Control) -> void:
	var width := RLTheme.line_height(side, SIDE_LINES)
	if side.custom_minimum_size.x != width:
		side.custom_minimum_size.x = width


func _frame(section: RLLiveSection, context: RLEditorContext) -> Control:
	var frame := VBoxContainer.new()
	frame.size_flags_vertical = Control.SIZE_EXPAND_FILL if section.place() == RLLiveSection.Place.MAIN else Control.SIZE_FILL
	if not section.heading().is_empty():
		var section_header := SectionHeader.new(section.heading())
		section_header.icon_name = section.icon_name()
		frame.add_child(section_header)
	var content := section.build(context)
	content.size_flags_vertical = frame.size_flags_vertical
	frame.add_child(content)
	return frame


## The sessions of the run the launcher reports; none while nothing trains.
func _runs() -> Array[LiveRun]:
	var launcher := _context.hub.launcher
	var runs: Array[LiveRun] = []
	if launcher.status == null or not RUN_STATES.has(launcher.state):
		return runs
	if launcher.request != null and launcher.request.mode.is_check():
		return runs
	for session in launcher.status.sessions:
		runs.append(LiveRun.new(session, launcher.status, launcher.paused))
	return runs


static func _folders(runs: Array[LiveRun]) -> PackedStringArray:
	var folders := PackedStringArray()
	for run in runs:
		folders.append(run.folder())
	return folders


## The run of the chosen behavior, else the first (which then becomes the chosen one).
func _chosen(runs: Array[LiveRun]) -> LiveRun:
	for run in runs:
		if run.behavior() == selected:
			return run
	if runs.is_empty():
		return null
	selected = runs[0].behavior()
	return runs[0]


func _show_empty() -> void:
	var launcher := _context.hub.launcher
	if launcher.state == LauncherStatus.LauncherState.TRAINING:
		empty.show_starting()
		return
	if _train_entry == null:
		empty.show_idle(null, "", "")
	else:
		empty.show_idle(_train_entry, _train_entry.disabled_reason(_context), _train_entry.detail(_context))


func _pause(paused: bool) -> void:
	var command := RLPauseCommand.new()
	command.paused = paused
	_context.hub.send(command)


func _show_in_runs() -> void:
	for run in _runs():
		if run.behavior() == selected and not run.folder().is_empty():
			_context.show_run(run.folder())


func _train() -> void:
	if _train_entry != null and _train_entry.is_enabled(_context):
		_train_entry.activate(_context)


func _on_message(message: RLDebugMessage) -> void:
	if _is_shown and message is RLTrainingStatusReport:
		refresh()


func _on_launch_changed() -> void:
	if _is_shown:
		refresh()
