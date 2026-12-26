@tool
class_name RLModelToolsTab
extends RLModelTab
## The Tools tab of a model: the toolbox, open on the model file. A file that was written again is opened again. focus(id) opens the
## tool with that id.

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


func build(context: RLEditorContext) -> Control:
	_context = context
	page = RLToolsPage.new(context)
	return page


func show(details: RLModelDetails) -> void:
	var entry := details.entry
	page.show_subject(ToolSubject.of_model(entry.path, entry.run, _context), FileAccess.get_modified_time(entry.path))


func focus(target: Variant) -> void:
	if target is String:
		page.open_tool(target)


func shown() -> void:
	page.set_active(true)


func hidden() -> void:
	page.set_active(false)
