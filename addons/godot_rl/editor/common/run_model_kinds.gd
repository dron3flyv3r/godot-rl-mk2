@tool
extends RefCounted
## Every kind of model file a run keeps: the project's global classes that extend RLRunModelKind, found once. A new kind
## is one class_name script. Preloaded, no class_name.

const GlobalClasses := preload("res://addons/godot_rl/runtime/global_classes.gd")

static var _kinds: Array[RLRunModelKind] = []
static var _indexed := false


## One of each kind, by order().
static func all() -> Array[RLRunModelKind]:
	_index()
	return _kinds


## The kind that is the class `script` (RLBestModelKind).
static func of(script: Script) -> RLRunModelKind:
	_index()
	for kind in _kinds:
		if kind.get_script() == script:
			return kind
	return null


## One of each kind by export_order().
static func for_export() -> Array[RLRunModelKind]:
	var kinds := all().duplicate()
	kinds.sort_custom(func(a: RLRunModelKind, b: RLRunModelKind) -> bool:
		return a.export_order() < b.export_order() or (a.export_order() == b.export_order() and a.id() < b.id()))
	return kinds


static func _index() -> void:
	if _indexed:
		return
	_indexed = true
	for script in GlobalClasses.extending(&"RLRunModelKind"):
		_kinds.append(script.new())
	_kinds.sort_custom(func(a: RLRunModelKind, b: RLRunModelKind) -> bool:
		return a.order() < b.order() or (a.order() == b.order() and a.id() < b.id()))
