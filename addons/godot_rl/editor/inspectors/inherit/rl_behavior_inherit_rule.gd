@tool
class_name RLBehaviorInheritRule
extends RLInheritRule
## A behavior's algorithm: its own while it overrides, else the Academy's default.

const ConfigChecks := preload("res://addons/godot_rl/editor/inspectors/support/config_checks.gd")
const EditedScene := preload("res://addons/godot_rl/editor/inspectors/support/edited_scene.gd")

const NONE_SET := "<no algorithm: set the Academy's default or override here>"


func handles(object: Object) -> bool:
	return object is RLBehavior


func settings(_object: Object) -> Array[StringName]:
	return [&"algorithm"]


func inherited_text(_object: Object, _setting: StringName, context: RLEditorContext) -> String:
	var inherited := _academy_default(context)
	if inherited == null:
		return NONE_SET
	var label := ConfigChecks.label_of(inherited)
	return "<Academy default: %s>" % (label if not label.is_empty() else inherited.get_script().get_global_name())


func tone(_object: Object, _setting: StringName, context: RLEditorContext) -> RLInfoBox.RLTone:
	return RLInfoBox.RLTone.WARNING if _academy_default(context) == null else RLInfoBox.RLTone.DIM


func _academy_default(context: RLEditorContext) -> Resource:
	var academy := EditedScene.academy_for(context)
	return academy.default_algorithm if academy != null else null
