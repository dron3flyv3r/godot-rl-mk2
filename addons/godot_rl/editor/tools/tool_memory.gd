@tool
extends RefCounted
## What this user left the tools at in this project: the tool that was open, and each tool's inputs and options. It is kept where the
## editor keeps the other per-user state (RLUiStateKey), outside C#, so it is there again after a build. Preloaded, no class_name.

static var open_tool := RLUiStateKey.new(&"tools/open", "")
static var saved_tools := RLUiStateKey.new(&"tools/saved", {})

var _editor: RLEditorPort


func _init(editor: RLEditorPort) -> void:
	_editor = editor


func last_tool() -> String:
	return _editor.project_state(open_tool)


func remember_tool(tool_id: String) -> void:
	if tool_id != last_tool():
		_editor.set_project_state(open_tool, tool_id)


## The tool's inputs and options as they were left; empty for a tool that was never open.
func saved_of(tool_id: String) -> Dictionary:
	return (_editor.project_state(saved_tools) as Dictionary).get(tool_id, {})


func save(tool_id: String, saved: Dictionary) -> void:
	if saved == saved_of(tool_id):
		return
	var all := (_editor.project_state(saved_tools) as Dictionary).duplicate()
	all[tool_id] = saved
	_editor.set_project_state(saved_tools, all)
