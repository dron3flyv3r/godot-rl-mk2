@tool
class_name RLAlgorithmInspector
extends RLInspectorSection
## An algorithm config (RLPpoConfig, a game's own) and an optimizer config in the Inspector: every setting that holds
## another resource, the optimizer slot first among them, is shown with its kind drop-down and its own settings open below,
## behind a line in the accent colour. Any optimizer kind found in the project is in the drop-down; an algorithm with
## several slots (SAC) shows each. Groups come from the config's own export groups.

const InfoBox := preload("res://addons/godot_rl/editor/ui/info_box.gd")
const AccentFrame := preload("res://addons/godot_rl/editor/ui/accent_frame.gd")
const ResourceFields := preload("res://addons/godot_rl/editor/ui/resource_fields.gd")
const ScriptFamily := preload("res://addons/godot_rl/editor/inspectors/support/script_family.gd")
const PropertyEdit := preload("res://addons/godot_rl/editor/inspectors/support/property_edit.gd")
const GlobalClasses := preload("res://addons/godot_rl/runtime/global_classes.gd")
const Contract := preload("res://addons/godot_rl/runtime/rl_contract.gd")

const OPTIMIZER := Contract.CSharpClasses.OPTIMIZER_CONFIG
const SLOTS_TITLE := "Optimizers"

## The slots of the object being listed.
var _slots: Array[StringName] = []


func title() -> String:
	return "Algorithm"


func order() -> int:
	return 30


func handles(object: Object) -> bool:
	return object is Resource and (ScriptFamily.includes(object, Contract.CSharpClasses.ALGORITHM_CONFIG) or ScriptFamily.includes(object, OPTIMIZER))


func parse_begin(object: Object, _sink: InspectorSink) -> void:
	_slots = _slots_of(object)


func parse_property(object: Object, property: StringName, sink: InspectorSink) -> bool:
	if not _slots.has(property):
		return false
	var fields := ResourceFields.new()
	fields.show_headings = false
	fields.apply = func(owner: Object, name: StringName, value: Variant) -> void: PropertyEdit.set_value(context, owner, name, value)
	fields.accepts = func(info: Dictionary) -> bool: return info["name"] == property
	fields.bind(object as Resource)
	var frame := AccentFrame.new()
	frame.add_child(fields)
	sink.add_control(frame)
	return true


func parse_end(object: Object, sink: InspectorSink) -> void:
	var optimizer_slots := _optimizer_slots_of(object)
	if optimizer_slots.is_empty():
		return
	var box := InfoBox.new(SLOTS_TITLE)
	box.set_lines(_slot_lines(optimizer_slots))
	sink.add_control(box)


func _slot_lines(slots: PackedStringArray) -> Array[InfoBox.Line]:
	var lines: Array[InfoBox.Line] = []
	var kinds := PackedStringArray()
	for script in GlobalClasses.extending(OPTIMIZER):
		kinds.append(String(script.get_global_name()))
	lines.append(InfoBox.Line.of("Each optimizer is its own resource. Kinds in this project: %s." % ", ".join(kinds), InfoBox.Tone.DIM))
	if slots.size() > 1:
		lines.append(InfoBox.Line.of("Slots: %s." % ", ".join(Array(slots).map(func(slot: String) -> String: return slot.capitalize())), InfoBox.Tone.DIM))
	return lines


## The settings of `object` that hold another resource of a project class.
func _slots_of(object: Object) -> Array[StringName]:
	var slots: Array[StringName] = []
	for info in object.get_property_list():
		if info["type"] == TYPE_OBJECT and info["hint"] == PROPERTY_HINT_RESOURCE_TYPE and info["usage"] & PROPERTY_USAGE_EDITOR \
				and not GlobalClasses.extending(StringName(info["hint_string"])).is_empty():
			slots.append(info["name"])
	return slots


func _optimizer_slots_of(object: Object) -> PackedStringArray:
	var slots := PackedStringArray()
	for info in object.get_property_list():
		if info["type"] == TYPE_OBJECT and info["hint"] == PROPERTY_HINT_RESOURCE_TYPE and info["hint_string"] == OPTIMIZER:
			slots.append(info["name"])
	return slots
