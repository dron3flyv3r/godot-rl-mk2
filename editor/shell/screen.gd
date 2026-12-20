@tool
extends VBoxContainer
## The GodotRL main screen: a top bar with a segmented control picking one of the screen's pages (every RLScreenPage, by
## order) and, after it, the current page's toolbar; the line of the run that trains; and the page itself, which owns the
## whole area under them. No page is listed here: they are found when the screen is made. context.show_page() switches
## to a page. Preloaded, no class_name.

const SegmentedControl := preload("res://addons/godot_rl/editor/ui/segmented_control.gd")
const ViewCatalog := preload("res://addons/godot_rl/editor/shell/view_catalog.gd")
const LiveStatusLine := preload("res://addons/godot_rl/editor/runs/live/live_status_line.gd")

var context: RLEditorContext
var pages: Array[RLScreenPage] = []
var segments := SegmentedControl.new()
var top_bar := HBoxContainer.new()
var status_line: LiveStatusLine
var _toolbars: Array[Control] = []
var _contents: Array[Control] = []
var _current := -1
var _active := false


func _init(context_: RLEditorContext) -> void:
	context = context_
	name = &"GodotRLScreen"
	size_flags_vertical = Control.SIZE_EXPAND_FILL
	top_bar.add_child(segments)
	add_child(top_bar)
	status_line = LiveStatusLine.new(context)
	add_child(status_line)
	for view in ViewCatalog.create(RLScreenPage, context):
		var page: RLScreenPage = view
		pages.append(page)
		segments.add_option(page.title())
		var content := page.build(context)
		content.size_flags_vertical = Control.SIZE_EXPAND_FILL
		content.visible = false
		add_child(content)
		_contents.append(content)
		var toolbar := page.build_toolbar(context)
		if toolbar == null:
			toolbar = Control.new()
		toolbar.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		toolbar.visible = false
		top_bar.add_child(toolbar)
		_toolbars.append(toolbar)
	segments.selected_changed.connect(_show)
	context.page_requested.connect(show_page)
	if not pages.is_empty():
		_show(0)


## Switches to the page of script `page`; nothing when no such page is shown.
func show_page(page: Script) -> void:
	var index := index_of(page)
	if index >= 0:
		segments.select(index)


func index_of(page: Script) -> int:
	for i in pages.size():
		if pages[i].get_script() == page:
			return i
	return -1


func current_page() -> RLScreenPage:
	return pages[_current] if _current >= 0 else null


func content_of(page: Script) -> Control:
	var index := index_of(page)
	return _contents[index] if index >= 0 else null


## What the page of script `page` put in the top bar (an empty control for a page with no toolbar), or null.
func toolbar_of(page: Script) -> Control:
	var index := index_of(page)
	return _toolbars[index] if index >= 0 else null


## The screen became the editor's main screen (true) or left it: the current page starts or stops watching.
func set_active(active: bool) -> void:
	if active == _active:
		return
	_active = active
	if _current < 0:
		return
	if active:
		pages[_current].shown()
	else:
		pages[_current].hidden()


func _show(index: int) -> void:
	if index == _current:
		return
	if _current >= 0:
		_toolbars[_current].visible = false
		_contents[_current].visible = false
		if _active:
			pages[_current].hidden()
	_current = index
	_toolbars[index].visible = true
	_contents[index].visible = true
	if _active:
		pages[index].shown()
