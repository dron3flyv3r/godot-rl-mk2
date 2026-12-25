@tool
class_name RLStandInRule
extends RLExportRule
## Puts an empty GDScript class (stand_in.gd) in the place of every C# training type, so scenes and scripts that name one
## still load. It keeps the type's UID, and files that name its path get the new one.

const StandIn := preload("res://addons/godot_rl/editor/export/stand_in.gd")
## Info: The game's scenes or scripts use C# training types; the exported game gets empty classes in their place.
## Fix: Nothing to fix: a game without .NET plays models, it does not train.
const STAND_INS := &"game_export.stand_ins"
## Error: Godot does not know the classes of the project's C# scripts, so the export cannot replace them.
## Fix: Build the C# project (the Build button), then export again.
const BUILD_FIRST := &"game_export.build_csharp_first"
const NAMING_SUFFIXES: PackedStringArray = [".tscn", ".tres", ".gd", ".godot"]
const UID_FILE := ".uid"


func apply(contents: RLExportContents, report: Array[RLDiagnostic]) -> void:
	if not contents.csharp.not_built.is_empty():
		report.append(RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, BUILD_FIRST, contents.csharp.not_built[0],
				"The C# project is not built, or was changed since."))
		return
	for path: String in contents.csharp.training:
		var stand_in := StandIn.path_of(path)
		contents.set_text(stand_in, StandIn.text_of(contents.csharp.training[path]))
		var uid := ResourceLoader.get_resource_uid(path)
		if uid != ResourceUID.INVALID_ID:
			contents.set_text(stand_in + UID_FILE, ResourceUID.id_to_text(uid) + "\n")
	var used := _rename_in_game_files(contents)
	if not used.is_empty():
		report.append(RLDiagnostic.make(RLDiagnostic.RLSeverity.INFO, STAND_INS, "",
				"%d training %s: %s. Scenes that use them still load. Nothing trains." % [used.size(),
				"type becomes an empty stand-in" if used.size() == 1 else "types become empty stand-ins", ", ".join(used)]))


## Gives every file that names a training type's path the path of its stand-in. Returns the names of the types the game uses.
func _rename_in_game_files(contents: RLExportContents) -> PackedStringArray:
	var training := contents.csharp.training
	var path_of_class := {}
	for path: String in training:
		var type: StringName = training[path].get_global_name()
		if not type.is_empty():
			path_of_class[String(type)] = path
	var quoted_script := RegEx.create_from_string("\"(res://[^\"\\n]+\\.cs)\"")
	var word := RegEx.create_from_string("\\b[A-Z]\\w+\\b")
	var comment := RegEx.create_from_string("#[^\\n]*")
	var used := {}
	for path in contents.paths():
		if path.begins_with(RLExportContents.PLUGIN) or not Array(NAMING_SUFFIXES).any(path.ends_with):
			continue
		var text := contents.text(path)
		var renamed := text
		for found in quoted_script.search_all(text):
			var script := found.get_string(1)
			if training.has(script):
				_use(used, script, path, contents)
				renamed = renamed.replace("\"%s\"" % script, "\"%s\"" % StandIn.path_of(script))
		if path.ends_with(".gd"):
			for found in word.search_all(comment.sub(text, "", true)):
				if path_of_class.has(found.get_string()):
					_use(used, path_of_class[found.get_string()], path, contents)
		if renamed != text:
			contents.set_text(path, renamed)
	var names := PackedStringArray(used.keys().map(func(script: String) -> String: return script.get_file().get_basename()))
	names.sort()
	return names


func _use(used: Dictionary, script: String, user: String, contents: RLExportContents) -> void:
	if not contents.preset.excludes(user):
		used[script] = true
