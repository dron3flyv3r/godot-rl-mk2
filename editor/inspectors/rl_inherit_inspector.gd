@tool
class_name RLInheritInspector
extends RLInspectorSection
## The Inspector's face of RLInherit for every owner an RLInheritRule describes: a setting whose override flag is off shows
## the value in force, read-only, in place of its own row ("<Academy default: PPO>" on a behavior, "4 (reach)" on an agent).
## It works on the object the Inspector lists, so a game's agent script without @tool is covered too.

const GlobalClasses := preload("res://addons/godot_rl/runtime/global_classes.gd")
const InheritedValueRow := preload("res://addons/godot_rl/editor/inspectors/inherit/inherited_value_row.gd")

const OVERRIDE_HINT := "Turn on %s to set this here."

var _rules: Array[RLInheritRule] = []


func _init() -> void:
	for script in GlobalClasses.extending(&"RLInheritRule"):
		_rules.append(script.new())


func title() -> String:
	return "Inherited settings"


func handles(object: Object) -> bool:
	return _rules.any(func(rule: RLInheritRule) -> bool: return rule.handles(object))


func parse_property(object: Object, property: StringName, sink: InspectorSink) -> bool:
	for rule in _rules:
		if not rule.handles(object) or not rule.settings(object).has(property) or RLInheritRule.overrides(object, property):
			continue
		var row := InheritedValueRow.new(rule.inherited_text(object, property, context), rule.tone(object, property, context))
		row.tooltip_text = OVERRIDE_HINT % (RLInherit.OVERRIDE_PREFIX + String(property)).capitalize()
		sink.add_property_editor(property, row)
		return true
	return false
