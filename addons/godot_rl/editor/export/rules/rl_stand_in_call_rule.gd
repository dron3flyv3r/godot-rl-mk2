@tool
class_name RLStandInCallRule
extends RLExportRule
## Warns about game scripts that call a method of a C# training type: its stand-in does nothing.

const StandIn := preload("res://addons/godot_rl/editor/export/stand_in.gd")
## Warning: A game script calls a method that a C# training type has; in the exported game it does nothing.
## Fix: If the call is on a training node, make sure the game does not need its answer.
const DOES_NOTHING := &"game_export.call_does_nothing"


func apply(contents: RLExportContents, report: Array[RLDiagnostic]) -> void:
	var owner_of := {}
	for path: String in contents.csharp.training:
		for method in StandIn.methods_of(contents.csharp.training[path]):
			owner_of[method["name"]] = path.get_file().get_basename()
	var call_pattern := RegEx.create_from_string("\\.([A-Z]\\w*)\\s*\\(")
	for path in contents.game_files([".gd"]):
		var lines := contents.text(path).split("\n")
		for i in lines.size():
			for found in call_pattern.search_all(lines[i].get_slice("#", 0)):
				var method := found.get_string(1)
				if owner_of.has(method):
					report.append(RLDiagnostic.make(RLDiagnostic.RLSeverity.WARNING, DOES_NOTHING, "%s:%d" % [path, i + 1],
							"Calls %s(). %s has a method of this name: if the call is on one, it does nothing in the exported game." % [method, owner_of[method]]))
