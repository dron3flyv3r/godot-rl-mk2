@tool
extends VBoxContainer
## The chosen run on the Runs page: the run header over a TabBar and the chosen tab's content. Every RLRunTab found is
## built once and hosted by a ViewTabs (relevance, the tab the user picked, shown/hidden/poll, focus). The tabs are
## handed the run when another run is chosen and when it moved (its RLRunEntry.revision grew, or it started or stopped
## training); a run that did not move is not shown again. While the page is not on screen nothing is shown: the view
## catches up when it comes back. Preloaded, no class_name.

const RLRunSet := preload("res://addons/godot_rl/editor/runs/run_set.gd")
const RLRunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")
const RLRunHeader := preload("res://addons/godot_rl/editor/runs/run_header.gd")
const ViewCatalog := preload("res://addons/godot_rl/editor/shell/view_catalog.gd")
const RLViewTabs := preload("res://addons/godot_rl/editor/ui/view_tabs.gd")

var header: RLRunHeader
var tab_bar := TabBar.new()
var tabs: RLViewTabs

var _set: RLRunSet
var _body := VBoxContainer.new()
## The run shown, its revision and whether it trained when it was shown.
var _shown: RLRunEntry
var _shown_revision := -1
var _shown_live := false
## A run moved while the page was not on screen.
var _behind := false


func _init(set_: RLRunSet, context: RLEditorContext) -> void:
	_set = set_
	header = RLRunHeader.new(context)
	add_child(header)
	add_child(tab_bar)
	_body.size_flags_vertical = Control.SIZE_EXPAND_FILL
	add_child(_body)
	tabs = RLViewTabs.with_tab_bar(tab_bar)
	for view in ViewCatalog.create(RLRunTab, context):
		var content := (view as RLRunTab).build(context, set_)
		content.size_flags_vertical = Control.SIZE_EXPAND_FILL
		_body.add_child(content)
		tabs.add(view as RLTabView, [content])
	_set.selection_changed.connect(show_selected)
	_set.list_changed.connect(_on_moved)
	_set.live_updated.connect(_on_moved)
	context.hub.launch_changed.connect(header.refresh_actions)
	show_selected()


## Shows the chosen run: the header, the tabs relevant to it, and the tab on screen handed the run.
func show_selected() -> void:
	var entry := _set.selected
	_shown = entry
	_shown_revision = entry.revision if entry != null else -1
	_shown_live = entry != null and entry.is_live()
	header.show_run(entry)
	tabs.set_subject(entry)
	tab_bar.visible = tabs.has_listed()
	_body.visible = tab_bar.visible


## The page came on screen (true) or left it: the tab on screen is told so, and a run that moved meanwhile is shown.
func set_active(active: bool) -> void:
	tabs.set_active(active)
	if active and _behind:
		_on_moved()


## The page's poll: the tab on screen reads what the run wrote since.
func poll() -> void:
	tabs.poll()


## Shows the tab of script `tab` (null: the one on screen) and has it bring `target` forward (null: nothing).
func open(tab: Script, target: Variant = null) -> void:
	tabs.open(tab, target)


func _on_moved() -> void:
	if not tabs.is_active():
		_behind = true
		return
	_behind = false
	var entry := _set.selected
	if entry != _shown or (entry != null and (entry.revision != _shown_revision or entry.is_live() != _shown_live)):
		show_selected()
