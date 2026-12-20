@tool
extends VBoxContainer
## The chosen model on the Models page: the model header over a TabBar and the chosen tab's content. Every RLModelTab
## found is built once, in order(); a tab is in the bar only while it is_relevant() for the chosen model. The tab on
## screen is handed the model when another is chosen; a tab off screen is handed it when it comes on screen. The tab the
## user picked is kept from model to model while it is relevant. A page without models says so, and a model whose file
## cannot be read shows why instead of its tabs. Preloaded, no class_name.

const ModelDetails := preload("res://addons/godot_rl/editor/models/model_details.gd")
const ModelEntry := preload("res://addons/godot_rl/editor/models/model_entry.gd")
const ModelHeader := preload("res://addons/godot_rl/editor/models/model_header.gd")
const ProjectDependencies := preload("res://addons/godot_rl/editor/common/project_dependencies.gd")
const ViewCatalog := preload("res://addons/godot_rl/editor/shell/view_catalog.gd")

## An action changed what is on disk: the lists are to be read again.
signal models_changed()

const NOTHING_SELECTED := "No models yet. Train a behavior, or export a run's model into the project."

var header: ModelHeader
var empty_label := Label.new()
var problem_label := Label.new()
var tab_bar := TabBar.new()
var tabs: Array[RLModelTab] = []

var _contents: Array[Control] = []
var _body := VBoxContainer.new()
var _details: ModelDetails
## The tab on screen (an index into tabs), -1 for none.
var _current := -1
## The tab the user picked last; null until one was.
var _picked: RLModelTab
## The tabs that have not been handed the chosen model as it is now.
var _stale: Array[bool] = []
var _active := false
var _syncing := false


func _init(context: RLEditorContext, project_root: String) -> void:
	header = ModelHeader.new(context, project_root)
	header.models_changed.connect(models_changed.emit)
	add_child(header)
	empty_label.text = NOTHING_SELECTED
	empty_label.size_flags_vertical = Control.SIZE_EXPAND_FILL
	empty_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	empty_label.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	add_child(empty_label)
	problem_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	add_child(problem_label)
	tab_bar.clip_tabs = true
	tab_bar.tab_changed.connect(_on_tab_changed)
	add_child(tab_bar)
	_body.size_flags_vertical = Control.SIZE_EXPAND_FILL
	add_child(_body)
	for view in ViewCatalog.create(RLModelTab, context):
		var tab: RLModelTab = view
		tabs.append(tab)
		tab_bar.add_tab(tab.title())
		var content := tab.build(context)
		content.size_flags_vertical = Control.SIZE_EXPAND_FILL
		content.visible = false
		_body.add_child(content)
		_contents.append(content)
		_stale.append(true)
	show_model(null, null, null, [])


## Shows `entry` (null: none) with its `details` (null: its file could not be read; `problems` say why) and what the
## project holds.
func show_model(entry: ModelEntry, details: ModelDetails, dependencies: ProjectDependencies, problems: Array[RLDiagnostic]) -> void:
	_details = details
	header.show_model(entry, details, dependencies)
	empty_label.visible = entry == null
	problem_label.visible = entry != null and details == null
	problem_label.text = "\n".join(problems.map(func(p: RLDiagnostic) -> String: return p.format())) if details == null else ""
	_stale.fill(true)
	var relevant := PackedInt32Array()
	for i in tabs.size():
		var is_relevant := details != null and tabs[i].is_relevant(details)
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


## The tab on screen; null for none.
func current_tab() -> RLModelTab:
	return tabs[_current] if _current >= 0 else null


## The tab of script `script`, or null.
func tab_of(script: Script) -> RLModelTab:
	for tab in tabs:
		if tab.get_script() == script:
			return tab
	return null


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
			_hand_model(index)
			if _active:
				tabs[index].shown()
	if index < 0:
		return
	if tab_bar.current_tab != index:
		_syncing = true
		tab_bar.current_tab = index
		_syncing = false
	_hand_model(index)


func _hand_model(index: int) -> void:
	if _stale[index] and _details != null:
		_stale[index] = false
		tabs[index].show_model(_details)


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
