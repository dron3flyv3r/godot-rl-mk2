@tool
extends VBoxContainer
## The GodotRL main screen: a top bar with a segmented control picking one of the screen's pages (every RLScreenPage, by
## order) and, after it, the current page's toolbar; the line of the run that trains; and the page itself, which owns the
## whole area under them. No page is listed here: they are found when the screen is made and hosted by a ViewTabs (the
## page and its toolbar shown together, shown()/hidden() while the screen is the editor's main screen).
## context.show_page() switches to a page. Preloaded, no class_name.

const RLSegmentedControl := preload("res://addons/godot_rl/editor/ui/segmented_control.gd")
const ViewCatalog := preload("res://addons/godot_rl/editor/shell/view_catalog.gd")
const RLViewTabs := preload("res://addons/godot_rl/editor/ui/view_tabs.gd")
const RLLiveStatusLine := preload("res://addons/godot_rl/editor/runs/live/live_status_line.gd")

var context: RLEditorContext
## Every page, in the screen's order.
var pages: Array[RLScreenPage] = []
var segments := RLSegmentedControl.new()
var top_bar := HBoxContainer.new()
var status_line: RLLiveStatusLine
var tabs: RLViewTabs


func _init(context_: RLEditorContext) -> void:
	context = context_
	name = &"GodotRLScreen"
	size_flags_vertical = Control.SIZE_EXPAND_FILL
	top_bar.add_child(segments)
	add_child(top_bar)
	status_line = RLLiveStatusLine.new(context)
	add_child(status_line)
	tabs = RLViewTabs.with_segments(segments)
	tabs.needs_subject = false
	tabs.shows_icons = false
	for view in ViewCatalog.create(RLScreenPage, context):
		var page: RLScreenPage = view
		pages.append(page)
		var content := page.build(context)
		content.size_flags_vertical = Control.SIZE_EXPAND_FILL
		add_child(content)
		var toolbar := page.build_toolbar(context)
		if toolbar == null:
			toolbar = Control.new()
		toolbar.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		top_bar.add_child(toolbar)
		tabs.add(page, [content, toolbar])
	tabs.set_subject(null)
	context.page_requested.connect(show_page)


## Switches to the page of script `page`; nothing when no such page is shown.
func show_page(page: Script) -> void:
	if page != null:
		tabs.pick(page)


func index_of(page: Script) -> int:
	return tabs.index_of(page)


func current_page() -> RLScreenPage:
	return tabs.current() as RLScreenPage


func content_of(page: Script) -> Control:
	var parts := tabs.parts_of(page)
	return parts[0] if not parts.is_empty() else null


## What the page of script `page` put in the top bar (an empty control for a page with no toolbar), or null.
func toolbar_of(page: Script) -> Control:
	var parts := tabs.parts_of(page)
	return parts[1] if not parts.is_empty() else null


## The screen became the editor's main screen (true) or left it: the current page starts or stops watching.
func set_active(active: bool) -> void:
	tabs.set_active(active)
