@tool
extends RefCounted
## Scripts, nodes and resources whose code the editor runs to read a declaration (observations, actions, a network
## trace). The editor runs no game script that is not @tool: its static vars stay empty and a scene's nodes (and a
## resource of such a script) are placeholders without code. So, in the editor only, a script that would not run is
## replaced by a @tool copy of its source (cached by path and source), whose static vars are initialized as in a game,
## and a placeholder by a fresh instance of that copy with its stored values. In a game every script runs and all
## three give back what they were given. The one place that decides how the editor runs game code. Preloaded, no
## class_name.

const TOOL_ANNOTATION := "@tool\n"
## The copy has no class name of its own: the original already holds it.
const CLASS_NAME := r"(?m)^class_name\s+\w+[ \t]*"

## How C# reaches this script (a behavior's network in the editor's trace). Mirrors GodotRL.Bridge.RunnableScripts.Bridge.
class Bridge:
	const SCRIPT := "res://addons/godot_rl/runtime/io/runnable_scripts.gd"
	const LIVE_RESOURCE := "live_resource"


## script path:source hash -> its @tool copy
static var _copies := {}
static var _class_name := RegEx.create_from_string(CLASS_NAME)


## `script`, or in the editor a @tool copy of it when its static vars would stay empty there.
static func runnable(script: Script) -> Script:
	if not script is GDScript or runs(script):
		return script
	return _cached_copy(script)


## Whether the nodes of `script` run its code here: always in a game; in the editor only a @tool script's (the others
## are placeholders). A C# script's static fields are initialized either way; a GDScript's only when it runs.
static func runs(script: Script) -> bool:
	return not Engine.is_editor_hint() or script.is_tool()


## A @tool copy of a GDScript: the same source without its class_name, so its static vars are initialized when it
## loads. Null when the copy does not compile.
static func copy_of(script: GDScript) -> GDScript:
	var copy := GDScript.new()
	copy.source_code = TOOL_ANNOTATION + _class_name.sub(script.source_code, "", true)
	return copy if copy.reload() == OK else null


## `node` when its code runs here; else a fresh instance of its runnable script with the node's stored values, which
## the caller frees (release()).
static func live(node: Node) -> Node:
	var script: Script = node.get_script()
	if script == null or runs(script):
		return node
	var source := runnable(script)
	if source == null:
		return null
	var copy: Node = source.new()
	copy.name = node.name
	_copy_stored(node, copy)
	return copy


## `resource` when its code runs here; else copy_resource(resource): a behavior's network script, or a C# config the
## editor loaded as a placeholder.
static func live_resource(resource: Resource) -> Resource:
	var script: Script = resource.get_script() if resource != null else null
	if script == null or runs(script):
		return resource
	return copy_resource(resource)


## A fresh instance of the runnable copy of `resource`'s script (a C# script is its own) with its stored values, its
## nested resources live too; null when the copy does not compile. Freed with its last reference.
static func copy_resource(resource: Resource) -> Resource:
	var script: Script = resource.get_script()
	var source: Script = _cached_copy(script) if script is GDScript else script
	if source == null:
		return null
	var copy: Resource = source.new()
	_copy_stored(resource, copy)
	return copy


## Frees what live() made for `node`.
static func release(copy: Node, node: Node) -> void:
	if copy != null and copy != node:
		copy.free()


static func _cached_copy(script: GDScript) -> GDScript:
	var key := "%s:%d" % [script.resource_path, script.source_code.hash()]
	if not _copies.has(key):
		_copies[key] = copy_of(script)
	return _copies[key]


static func _copy_stored(from: Object, to: Object) -> void:
	for property in from.get_property_list():
		if property["usage"] & PROPERTY_USAGE_STORAGE != 0 and property["name"] != &"script":
			var value: Variant = from.get(property["name"])
			to.set(property["name"], live_resource(value) if value is Resource else value)
