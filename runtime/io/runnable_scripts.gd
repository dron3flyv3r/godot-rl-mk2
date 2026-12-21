@tool
extends RefCounted
## Scripts and nodes whose code a declaration runs, also in the editor. The editor runs no game script that is not
## @tool: its static vars stay empty and a scene's nodes are placeholders without code. So, in the editor only, a
## script that would not run is replaced by a @tool copy of its source (cached by path and source), whose static vars
## are initialized as in a game, and a placeholder node by a fresh instance of that copy with the node's stored values.
## In a game every script runs and both give back what they were given. Preloaded, no class_name.

const TOOL_ANNOTATION := "@tool\n"
## The copy has no class name of its own: the original already holds it.
const CLASS_NAME := r"(?m)^class_name\s+\w+[ \t]*"

## script path:source hash -> its @tool copy
static var _copies := {}
static var _class_name := RegEx.create_from_string(CLASS_NAME)


## `script`, or in the editor a @tool copy of it when its static vars would stay empty there.
static func runnable(script: Script) -> Script:
	if not script is GDScript or runs(script):
		return script
	var key := "%s:%d" % [script.resource_path, script.source_code.hash()]
	if not _copies.has(key):
		_copies[key] = copy_of(script)
	return _copies[key]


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
	for property in node.get_property_list():
		if property["usage"] & PROPERTY_USAGE_STORAGE != 0 and property["name"] != &"script":
			copy.set(property["name"], node.get(property["name"]))
	return copy


## Frees what live() made for `node`.
static func release(copy: Node, node: Node) -> void:
	if copy != null and copy != node:
		copy.free()
