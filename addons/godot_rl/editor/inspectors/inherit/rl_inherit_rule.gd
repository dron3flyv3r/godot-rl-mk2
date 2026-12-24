@tool
@abstract
class_name RLInheritRule
extends RefCounted
## Which Inspector objects inherit settings from the owner above them (RLInherit), and what a setting that does not
## override shows: one subclass per kind of owner, found by class, so a new owner is a new file. The inspector section
## (rl_inherit_inspector.gd) replaces the row of every inherited setting of an owner with what is in force, whether the
## owner is a plugin class or a game's own subclass whose script the editor never runs.

const RLInfoBox := preload("res://addons/godot_rl/editor/ui/info_box.gd")


## True for the objects whose settings this rule describes.
@abstract func handles(object: Object) -> bool


## The settings of `object` that take the value above them unless overridden: each is a property with a flag property
## named by the RLInherit convention (override_<name>).
@abstract func settings(object: Object) -> Array[StringName]


## What `setting` shows while the object does not override it: the value in force and where it comes from.
@abstract func inherited_text(object: Object, setting: StringName, context: RLEditorContext) -> String


## How the shown value is drawn (a missing value is a warning).
func tone(_object: Object, _setting: StringName, _context: RLEditorContext) -> RLInfoBox.RLTone:
	return RLInfoBox.RLTone.DIM


## True when `object` overrides `setting`.
static func overrides(object: Object, setting: StringName) -> bool:
	return bool(object.get(RLInherit.OVERRIDE_PREFIX + String(setting)))
