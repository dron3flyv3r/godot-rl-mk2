@tool
class_name RLUiStateKey
extends RefCounted
## A typed key of the editor's per-user UI state for this project (the run list collapsed or not, folded chart groups,
## the chart columns). Declare one as a static var next to the code that reads it, with the value it has before it was
## ever set; read and write it through RLEditorPort.project_state() / set_project_state(). The name is where the editor
## keeps it (its project metadata, section "godot_rl"); give it the owner's prefix ("runs/list_collapsed") so two keys
## never share one.

var name: StringName
var default: Variant


func _init(name_: StringName, default_: Variant) -> void:
	name = name_
	default = default_
