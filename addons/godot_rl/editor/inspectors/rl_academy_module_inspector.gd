@tool
class_name RLAcademyModuleInspector
extends RLInspectorSection
## A module of the Academy (any RLAcademyModule, the curriculum included) in the Inspector: the behaviors it covers are a
## check box for each behavior of the edited scene instead of a raw array of objects.

const RLContract := preload("res://addons/godot_rl/runtime/rl_contract.gd")
const ScriptFamily := preload("res://addons/godot_rl/editor/inspectors/support/script_family.gd")
const EditedScene := preload("res://addons/godot_rl/editor/inspectors/support/edited_scene.gd")
const RLSceneCensus := preload("res://addons/godot_rl/editor/inspectors/support/scene_census.gd")
const PropertyEdit := preload("res://addons/godot_rl/editor/inspectors/support/property_edit.gd")
const BehaviorChecklist := preload("res://addons/godot_rl/editor/inspectors/modules/behavior_checklist.gd")

const CAPTION := "Behaviors"


func title() -> String:
	return "Academy module"


func order() -> int:
	return 15


func handles(object: Object) -> bool:
	return ScriptFamily.includes(object, RLContract.RLCSharpClasses.ACADEMY_MODULE)


func parse_property(object: Object, property: StringName, sink: RLInspectorSink) -> bool:
	if property != RLContract.RLAcademyModuleContract.BEHAVIORS:
		return false
	var root := EditedScene.root(context)
	var census := RLSceneCensus.of(root if root != null else EditedScene.top_of(object as Node))
	var available: Array[RLBehavior] = []
	for use in census.uses:
		available.append(use.behavior)
	var checklist := BehaviorChecklist.new()
	checklist.caption = CAPTION
	checklist.apply = func(owner: Object, name: StringName, value: Variant) -> void: PropertyEdit.set_value(context, owner, name, value)
	checklist.bind(object, property, available)
	sink.add_property_editor(property, checklist)
	return true
