@tool
extends RefCounted
## Scripts, nodes and resources whose code the editor runs to read a declaration (observations, actions, a network
## trace). The editor runs no game script that is not @tool: its static vars stay empty and a scene's nodes (and a
## resource of such a script) are placeholders without code. So, in the editor only, a script that would not run is
## replaced by a @tool copy of its source, whose static vars are initialized as in a game, and a placeholder by a fresh
## instance of that copy with its stored values. In a game every script runs and all three give back what they were
## given. The one place that decides how the editor runs game code. Preloaded, no class_name.
##
## A copy reads as its original and runs as the game would: each game script it extends or preloads that is not @tool is
## copied too, and the copies name each other's files, so the static vars of every one of them are initialized. The
## copies are files in the project's cache folder, which the editor does not scan, a folder per version. @tool goes on
## each source's first line, so every line keeps its number; relative paths are made absolute. source_file() and
## script_path() give the original's path where the engine names a copy's file. One copy is kept per script, made again
## when the source of the script, of a script it extends or preloads (through scripts that are not @tool), or of a game
## script it names by class name changes. Limit: a global class the copy only names (not extends) is the original, so
## its static vars stay empty in the editor (its constants are read); preload it to have it copied.

const RLScriptSource := preload("res://addons/godot_rl/runtime/io/script_source.gd")

## Where the copies are written: the project's cache folder, which the editor does not scan.
const COPIES_FOLDER := "res://.godot/godot_rl/runnable_scripts/"
## The plugin's scripts are @tool and are no part of a game's version.
const PLUGIN_FOLDER := "res://addons/godot_rl/"

## How C# reaches this script (a behavior's network in the editor's trace). Mirrors GodotRL.Bridge.RunnableScripts.Bridge.
class RLBridge:
	const SCRIPT := "res://addons/godot_rl/runtime/io/runnable_scripts.gd"
	const LIVE_RESOURCE := "live_resource"
	const SCRIPT_PATH := "script_path"


## The original's key (its path, or its id when it has none) -> its @tool copy
static var _copies := {}
## The original's key -> the version its copy was made from (version_of())
static var _versions := {}
## A copy's file -> the original's path
static var _origins := {}
## [the script's key, its source's hash] -> what that source reads (ScriptSource)
static var _sources := {}
static var _as_editor := false
static var _cleared := false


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


## A @tool copy of a GDScript, made now: the same source with @tool in front, without its class_name, with its paths
## absolute, and the game scripts it extends or preloads that are not @tool copied with it, so its static vars, and
## theirs, are initialized when it loads. Null when the copy does not compile.
static func copy_of(script: GDScript) -> GDScript:
	return _copy(script, version_of(script))


## What decides when a copy is made again: the sources of `script`, of the scripts it extends or preloads (through
## those that are not @tool) and of the game scripts they name by class name.
static func version_of(script: Script) -> String:
	var sources := PackedStringArray()
	var named := {}
	for member in _members(script):
		sources.append("%s:%d" % [member.resource_path, member.source_code.hash()])
		for name: String in _source(member).class_names:
			named[name] = true
	var classes := _game_classes()
	for name: String in named:
		if classes.has(name):
			var named_script: Script = load(classes[name])
			sources.append("%s:%d" % [classes[name], named_script.source_code.hash() if named_script != null else 0])
	return "\n".join(sources).md5_text()


## `file` as a person finds it: the original's path for a copy's file, else `file`.
static func source_file(file: String) -> String:
	return _origins.get(file, file)


## The path of `script`'s file; the original's for a copy.
static func script_path(script: Script) -> String:
	return "" if script == null else source_file(script.resource_path)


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
	var key: Variant = _key_of(script)
	var version := version_of(script)
	if _versions.get(key) != version:
		_forget(key)
		_copies[key] = _copy(script, version)
		_versions[key] = version
	return _copies[key]


static func _key_of(script: Script) -> Variant:
	if script.resource_path.is_empty():
		return script.get_instance_id()
	return script.resource_path


## `script`, then each script it extends or preloads, reached through scripts that are not @tool (a @tool script's own
## reads are its own), the plugin's left out.
static func _members(script: Script) -> Array[Script]:
	var members: Array[Script] = [script]
	var at := 0
	while at < members.size():
		var member := members[at]
		at += 1
		if member != script and runs(member):
			continue
		for read in _reads(member):
			if not members.has(read) and not read.resource_path.begins_with(PLUGIN_FOLDER):
				members.append(read)
	return members


static func _reads(script: Script) -> Array[Script]:
	var reads: Array[Script] = []
	if script.get_base_script() != null:
		reads.append(script.get_base_script())
	for path in _source(script).paths:
		var read := RLScriptSource.script_at(path)
		if read != null and not reads.has(read):
			reads.append(read)
	return reads


static func _source(script: Script) -> RLScriptSource:
	var key := [_key_of(script), script.source_code.hash()]
	if not _sources.has(key):
		_sources[key] = RLScriptSource.of(script)
	return _sources[key]


## Global class name -> path, for the game's classes (not the plugin's).
static func _game_classes() -> Dictionary:
	var classes := {}
	for entry in ProjectSettings.get_global_class_list():
		if not String(entry["path"]).begins_with(PLUGIN_FOLDER):
			classes[String(entry["class"])] = entry["path"]
	return classes


## Writes the copies of `script` and of its members that are not @tool into the version's folder, and compiles the
## script's copy from there; the members' copies load as it compiles. The copy has its file's path but stays out of
## the resource cache: a script made in memory reads as an unsaved edit, and saving a scene writes every cached one
## again, so a cached copy would be rewritten at each save (and fail once its folder is gone).
static func _copy(script: GDScript, version: String) -> GDScript:
	if not _cleared:
		_remove_folder(COPIES_FOLDER)
		_cleared = true
	var folder := COPIES_FOLDER.path_join(version)
	var files := {}
	for member in _members(script):
		if member == script or (member is GDScript and not runs(member)):
			files[member] = folder.path_join(_file_name(member))
	for member: GDScript in files:
		DirAccess.make_dir_recursive_absolute(String(files[member]).get_base_dir())
		var file := FileAccess.open(files[member], FileAccess.WRITE)
		if file == null:
			return null
		file.store_string(RLScriptSource.copy_text(member, files))
		file.close()
		_origins[files[member]] = member.resource_path
	var copy := GDScript.new()
	copy.source_code = RLScriptSource.copy_text(script, files)
	copy.set_path_cache(files[script])
	if copy.reload() != OK:
		return null
	return copy


## Where a script's copy lives in its version's folder: its path from res://, or its id when it has none.
static func _file_name(script: Script) -> String:
	if script.resource_path.is_empty():
		return "script_%d.gd" % script.get_instance_id()
	var path := script.resource_path.trim_prefix("res://").replace("::", "/")
	return path if path.get_extension() == "gd" else path + ".gd"


static func _forget(key: Variant) -> void:
	var old: GDScript = _copies.get(key)
	if old != null and not old.resource_path.is_empty():
		var folder := old.resource_path.trim_prefix(COPIES_FOLDER).get_slice("/", 0)
		for file: String in _origins.keys():
			if file.begins_with(COPIES_FOLDER.path_join(folder) + "/"):
				_origins.erase(file)
		_remove_folder(COPIES_FOLDER.path_join(folder))
	_copies.erase(key)
	_versions.erase(key)


static func _remove_folder(folder: String) -> void:
	if not DirAccess.dir_exists_absolute(folder):
		return
	for sub in DirAccess.get_directories_at(folder):
		_remove_folder(folder.path_join(sub))
	for file in DirAccess.get_files_at(folder):
		DirAccess.remove_absolute(folder.path_join(file))
	DirAccess.remove_absolute(folder)


static func _copy_stored(from: Object, to: Object) -> void:
	for property in from.get_property_list():
		if property["usage"] & PROPERTY_USAGE_STORAGE != 0 and property["name"] != &"script":
			var value: Variant = from.get(property["name"])
			to.set(property["name"], live_resource(value) if value is Resource else value)
