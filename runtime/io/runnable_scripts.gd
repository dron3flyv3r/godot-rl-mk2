@tool
extends RefCounted
## Scripts, nodes and resources whose code the editor runs to read a declaration (observations, actions, a network
## trace). The editor runs no game script that is not @tool: its static vars stay empty and a scene's nodes (and a
## resource of such a script) are placeholders without code. So, in the editor only, a script that would not run is
## replaced by a @tool copy of its source, whose static vars are initialized as in a game, and a placeholder by a fresh
## instance of that copy with its stored values. In a game every script runs and all three give back what they were
## given. The one place that decides how the editor runs game code. Preloaded, no class_name.
##
## A copy reads as its original: @tool goes on the source's first line, so every line keeps its number; its relative
## preload and extends paths are made absolute, as the copy has no folder of its own; source_file() and script_path()
## give the original's path where the engine names the copy. One copy is kept per script, made again when the script
## or a script it extends changes.

## On the first line, before what is there: no line moves.
const TOOL_ANNOTATION := "@tool "
## The copy has no class name of its own: the original already holds it.
const CLASS_NAME := r"(?m)^class_name[ \t]+\w+[ \t]*"
## A path the copy would read from its own folder: preload("block.gd"), extends "base.gd" (group 2: in double quotes,
## group 3: in single quotes).
const RELATIVE_PATH := "(\\bpreload\\s*\\(\\s*|\\bextends\\s+)(?:\"([^\"\\n]*)\"|'([^'\\n]*)')"
## How the engine names the file of a script without a path (a copy).
const UNSAVED_FILE := "gdscript://%d.gd"

## How C# reaches this script (a behavior's network in the editor's trace). Mirrors GodotRL.Bridge.RunnableScripts.Bridge.
class Bridge:
	const SCRIPT := "res://addons/godot_rl/runtime/io/runnable_scripts.gd"
	const LIVE_RESOURCE := "live_resource"
	const SCRIPT_PATH := "script_path"


## The original's key (its path, or its id when it has none) -> its @tool copy
static var _copies := {}
## The original's key -> the sources its copy was made from (the script's, then each base's)
static var _versions := {}
## A copy's file as the engine names it -> the original's path
static var _origins := {}
static var _as_editor := false
static var _class_name := RegEx.create_from_string(CLASS_NAME)
static var _relative_path := RegEx.create_from_string(RELATIVE_PATH)


## `script`, or in the editor a @tool copy of it when its static vars would stay empty there.
static func runnable(script: Script) -> Script:
	if not script is GDScript or runs(script):
		return script
	return _cached_copy(script)


## Whether the nodes of `script` run its code here: always in a game; in the editor only a @tool script's (the others
## are placeholders). A C# script's static fields are initialized either way; a GDScript's only when it runs.
static func runs(script: Script) -> bool:
	return not in_editor() or script.is_tool()


## Whether game code is read as the editor reads it: in the editor, or inside as_editor().
static func in_editor() -> bool:
	return _as_editor or Engine.is_editor_hint()


## Calls `body` with game code read as the editor reads it (every script that is not @tool through its copy) and
## returns what it returns: the editor's path, taken outside the editor, as its tests do.
static func as_editor(body: Callable) -> Variant:
	var outer := _as_editor
	_as_editor = true
	var result: Variant = body.call()
	_as_editor = outer
	return result


## A @tool copy of a GDScript: the same source with @tool in front, without its class_name and with its relative paths
## made absolute, so its static vars are initialized when it loads. Null when the copy does not compile.
static func copy_of(script: GDScript) -> GDScript:
	var source := _class_name.sub(script.source_code, "", true)
	var copy := GDScript.new()
	copy.source_code = TOOL_ANNOTATION + _absolute_paths(source, script.resource_path.get_base_dir())
	if copy.reload() != OK:
		return null
	_origins[UNSAVED_FILE % copy.get_instance_id()] = script.resource_path
	return copy


## `file` as a person finds it: the original's path for the file the engine names for a copy, else `file`.
static func source_file(file: String) -> String:
	return _origins.get(file, file)


## The path of `script`'s file; the original's for a copy.
static func script_path(script: Script) -> String:
	if script == null:
		return ""
	if not script.resource_path.is_empty():
		return script.resource_path
	return _origins.get(UNSAVED_FILE % script.get_instance_id(), "")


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
	var key: Variant = script.get_instance_id()
	if not script.resource_path.is_empty():
		key = script.resource_path
	var version := _version_of(script)
	if _versions.get(key) != version:
		_forget(key)
		_copies[key] = copy_of(script)
		_versions[key] = version
	return _copies[key]


## What a copy is compiled from: the script's source and every base's (the copy holds its base's member layout, and
## the engine never recompiles a copy when its base changes).
static func _version_of(script: Script) -> PackedInt64Array:
	var version := PackedInt64Array()
	var cursor := script
	while cursor != null:
		version.append(cursor.source_code.hash())
		cursor = cursor.get_base_script()
	return version


static func _forget(key: Variant) -> void:
	var old: GDScript = _copies.get(key)
	if old != null:
		_origins.erase(UNSAVED_FILE % old.get_instance_id())
	_copies.erase(key)
	_versions.erase(key)


## `source` with each relative preload and extends path made absolute from `folder`.
static func _absolute_paths(source: String, folder: String) -> String:
	var out := ""
	var cursor := 0
	for found in _relative_path.search_all(source):
		var group := 2 if found.get_start(2) >= 0 else 3
		var path := found.get_string(group)
		if path.contains("://"):
			continue
		out += source.substr(cursor, found.get_start(group) - cursor) + folder.path_join(path).simplify_path()
		cursor = found.get_end(group)
	return out + source.substr(cursor)


static func _copy_stored(from: Object, to: Object) -> void:
	for property in from.get_property_list():
		if property["usage"] & PROPERTY_USAGE_STORAGE != 0 and property["name"] != &"script":
			var value: Variant = from.get(property["name"])
			to.set(property["name"], live_resource(value) if value is Resource else value)
