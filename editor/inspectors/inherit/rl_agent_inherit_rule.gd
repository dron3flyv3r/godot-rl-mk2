@tool
class_name RLAgentInheritRule
extends RLInheritRule
## An agent's decision period and repeat-actions choice: its own while it overrides, else its behavior's. Applies to the
## plugin's agent leaves and to a game's subclasses of them (a script without @tool, which the editor does not run, so
## its own greying never happens).

const EditedScene := preload("res://addons/godot_rl/editor/inspectors/support/edited_scene.gd")

const BEHAVIOR := &"behavior"
const NO_BEHAVIOR := "<no behavior: the default>"


func handles(object: Object) -> bool:
	return object is Node and EditedScene.is_agent(object) and BEHAVIOR in object


func settings(_object: Object) -> Array[StringName]:
	return [&"decision_period", &"repeat_actions"]


func inherited_text(object: Object, setting: StringName, _context: RLEditorContext) -> String:
	var behavior := object.get(BEHAVIOR) as RLBehavior
	if behavior == null:
		return NO_BEHAVIOR
	return "%s (%s)" % [_shown(behavior.get(setting)), behavior.get_display_name()]


func _shown(value: Variant) -> String:
	return "on" if value is bool and value else "off" if value is bool else str(value)
