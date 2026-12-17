@tool
extends HSplitContainer
## The GodotRL main screen: a segmented control picking one of the screen's pages (every RLScreenPage, by order), the
## page's sidebar under it and the page itself beside. The sidebar column is one width for every page. No page is listed
## here: they are found when the screen is made. context.show_page() switches to a page. Preloaded, no class_name.

const SegmentedControl := preload("res://addons/godot_rl/editor/ui/segmented_control.gd")
const ViewCatalog := preload("res://addons/godot_rl/editor/shell/view_catalog.gd")
const LiveStatusLine := preload("res://addons/godot_rl/editor/live/live_status_line.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

## The sidebar column's width in font sizes: a run's name and its detail fit a row.
const SIDEBAR_WIDTH_EM := 20

var context: RLEditorContext
var pages: Array[RLScreenPage] = []
var segments := SegmentedControl.new()
var status_line: LiveStatusLine
var _sidebars: Array[Control] = []
var _contents: Array[Control] = []
var _current := -1
var _active := false
var _left := VBoxContainer.new()


func _init(context_: RLEditorContext) -> void:
	context = context_
	name = &"GodotRLScreen"
	size_flags_vertical = Control.SIZE_EXPAND_FILL
	add_child(_left)
	_left.add_child(segments)
	var sidebar_holder := VBoxContainer.new()
	sidebar_holder.size_flags_vertical = Control.SIZE_EXPAND_FILL
	_left.add_child(sidebar_holder)
	var content_holder := VBoxContainer.new()
	content_holder.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	add_child(content_holder)
	status_line = LiveStatusLine.new(context)
	content_holder.add_child(status_line)
	for view in ViewCatalog.create(RLScreenPage, context):
		var page: RLScreenPage = view
		pages.append(page)
		segments.add_option(page.title())
		var sidebar := page.build_sidebar(context)
		if sidebar == null:
			sidebar = Control.new()
		sidebar.size_flags_vertical = Control.SIZE_EXPAND_FILL
		sidebar.visible = false
		sidebar_holder.add_child(sidebar)
		_sidebars.append(sidebar)
		var content := page.build(context)
		content.size_flags_vertical = Control.SIZE_EXPAND_FILL
		content.visible = false
		content_holder.add_child(content)
		_contents.append(content)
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


func sidebar_of(page: Script) -> Control:
	var index := index_of(page)
	return _sidebars[index] if index >= 0 else null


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
		_sidebars[_current].visible = false
		_contents[_current].visible = false
		if _active:
			pages[_current].hidden()
	_current = index
	_sidebars[index].visible = true
	_contents[index].visible = true
	if _active:
		pages[index].shown()


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		var width := RLTheme.font_size(_left) * SIDEBAR_WIDTH_EM
		if _left.custom_minimum_size.x != width:
			_left.custom_minimum_size.x = width
