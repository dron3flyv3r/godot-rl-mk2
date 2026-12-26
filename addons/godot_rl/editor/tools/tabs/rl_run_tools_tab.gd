@tool
class_name RLRunToolsTab
extends RLRunTab
## The Tools tab of a run: the toolbox, open on the run. focus(id) opens the tool with that id.

const RLToolsPage := preload("res://addons/godot_rl/editor/tools/page/tools_page.gd")
const ToolSubject := preload("res://addons/godot_rl/editor/tools/tool_subject.gd")

var page: RLToolsPage

var _context: RLEditorContext


func title() -> String:
	return "Tools"


func order() -> int:
	return 40


func icon_name() -> StringName:
	return &"Tools"


func build(context: RLEditorContext, _runs: RLRunSet) -> Control:
	_context = context
	page = RLToolsPage.new(context)
	return page


func show(entry: RLRunEntry) -> void:
	page.show_subject(ToolSubject.of_run(entry.run, _context))


func focus(target: Variant) -> void:
	if target is String:
		page.open_tool(target)


func shown() -> void:
	page.set_active(true)


func hidden() -> void:
	page.set_active(false)
