@tool
extends VBoxContainer
## The chosen run on the Runs page: the run header over a TabBar and the chosen tab's content. Every RLRunTab found is
## built once, in order(); a tab is in the bar only while it is_relevant() for the chosen run. The tab on screen is
## handed the run when another run is chosen and when the run's live state moves; a tab off screen is handed it when it
## comes on screen. The tab the user picked is kept from run to run while it is relevant. While the page is shown the
## tab on screen is told shown(), polled with the page and told hidden() when it leaves. Preloaded, no class_name.

const RunSet := preload("res://addons/godot_rl/editor/runs/run_set.gd")
const RunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")
const RunHeader := preload("res://addons/godot_rl/editor/runs/run_header.gd")
const ViewCatalog := preload("res://addons/godot_rl/editor/shell/view_catalog.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

## An action changed what is on disk: the runs are to be read again.
signal runs_changed()

var header: RunHeader
var tab_bar := TabBar.new()
var tabs: Array[RLRunTab] = []

var _set: RunSet
var _contents: Array[Control] = []
var _body := VBoxContainer.new()
## The tab on screen (an index into tabs), -1 for none.
var _current := -1
## The tab the user picked last; null until one was.
var _picked: RLRunTab
## The tabs that have not been handed the chosen run as it is now.
var _stale: Array[bool] = []
var _active := false
var _shown_running := false
var _syncing := false


func _init(set_: RunSet, context: RLEditorContext) -> void:
	_set = set_
	header = RunHeader.new(context)
	header.runs_changed.connect(runs_changed.emit)
	add_child(header)
	tab_bar.clip_tabs = true
	tab_bar.tab_changed.connect(_on_tab_changed)
	add_child(tab_bar)
	_body.size_flags_vertical = Control.SIZE_EXPAND_FILL
	add_child(_body)
	for view in ViewCatalog.create(RLRunTab, context):
		var tab: RLRunTab = view
		tabs.append(tab)
		tab_bar.add_tab(tab.title())
		var content := tab.build(context, set_)
		content.size_flags_vertical = Control.SIZE_EXPAND_FILL
		content.visible = false
		_body.add_child(content)
		_contents.append(content)
		_stale.append(true)
	_set.selection_changed.connect(show_selected)
	_set.list_changed.connect(show_selected)
	_set.live_updated.connect(_on_live_updated)
	context.hub.launch_changed.connect(header.refresh_actions)
	context.hub.message_received.connect(_on_message)
	show_selected()


## Shows the chosen run: the header, the tabs relevant to it, and the tab on screen handed the run.
func show_selected() -> void:
	var entry := _set.selected
	_shown_running = entry != null and entry.run.is_running()
	header.show_run(entry)
	_stale.fill(true)
	var relevant := PackedInt32Array()
	for i in tabs.size():
		var is_relevant := entry != null and tabs[i].is_relevant(entry)
		_set_tab_hidden(i, not is_relevant)
		if is_relevant:
			relevant.append(i)
	tab_bar.visible = not relevant.is_empty()
	_body.visible = not relevant.is_empty()
	_select_tab(_tab_to_show(relevant))


## The page came on screen (true) or left it: the tab on screen is told so.
func set_active(active: bool) -> void:
	if active == _active:
		return
	_active = active
	if _current < 0:
		return
	if active:
		tabs[_current].shown()
	else:
		tabs[_current].hidden()


## The page's poll: the tab on screen reads what the run wrote since.
func poll() -> void:
	if _active and _current >= 0:
		tabs[_current].poll()


## The tab on screen; null for none.
func current_tab() -> RLRunTab:
	return tabs[_current] if _current >= 0 else null


## The tab of script `script`, or null.
func tab_of(script: Script) -> RLRunTab:
	for tab in tabs:
		if tab.get_script() == script:
			return tab
	return null


## Whether the tab of script `script` is in the bar for the chosen run.
func is_tab_listed(script: Script) -> bool:
	var index := tabs.find(tab_of(script))
	return index >= 0 and tab_bar.visible and not tab_bar.is_tab_hidden(index)


## The titles of the tabs in the bar, left to right.
func listed_titles() -> PackedStringArray:
	var titles := PackedStringArray()
	for i in tabs.size():
		if not tab_bar.is_tab_hidden(i):
			titles.append(tab_bar.get_tab_title(i))
	return titles


## Shows the tab of script `script` as a click on it would.
func pick(script: Script) -> void:
	var index := tabs.find(tab_of(script))
	if index >= 0 and not tab_bar.is_tab_hidden(index):
		tab_bar.current_tab = index


## The tab the user picked when it is relevant, else the first relevant one; -1 when none is.
func _tab_to_show(relevant: PackedInt32Array) -> int:
	var picked := tabs.find(_picked)
	if picked >= 0 and relevant.has(picked):
		return picked
	return relevant[0] if not relevant.is_empty() else -1


func _select_tab(index: int) -> void:
	if index != _current:
		if _current >= 0:
			_contents[_current].visible = false
			if _active:
				tabs[_current].hidden()
		_current = index
		if index >= 0:
			_contents[index].visible = true
			_hand_run(index)
			if _active:
				tabs[index].shown()
	if index < 0:
		return
	if tab_bar.current_tab != index:
		_syncing = true
		tab_bar.current_tab = index
		_syncing = false
	_hand_run(index)


func _hand_run(index: int) -> void:
	if _stale[index] and _set.selected != null:
		_stale[index] = false
		tabs[index].show_run(_set.selected)


func _set_tab_hidden(index: int, hidden: bool) -> void:
	if tab_bar.is_tab_hidden(index) != hidden:
		_syncing = true
		tab_bar.set_tab_hidden(index, hidden)
		_syncing = false


func _on_tab_changed(index: int) -> void:
	if _syncing or index < 0 or index >= tabs.size():
		return
	_picked = tabs[index]
	_select_tab(index)


func _on_live_updated() -> void:
	var entry := _set.selected
	if entry != null and (entry.run.is_running() or _shown_running):
		show_selected()


func _on_message(message: RLDebugMessage) -> void:
	if message is RLTrainingStatusReport:
		header.refresh_actions()
		if _set.selected != null and _set.selected.is_live():
			show_selected()


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		for i in tabs.size():
			var icon_name := tabs[i].icon_name()
			var has_icon := not icon_name.is_empty() and RLTheme.has_icon(self, icon_name)
			tab_bar.set_tab_icon(i, RLTheme.icon(self, icon_name) if has_icon else null)
