@tool
class_name RLArenaCopiesRule
extends RLExportRule
## Stops an export of a game with arena copies (RLArenaCopies, RLArenaCopies3D) in it: they put their agents in Train mode,
## so without training those act at random. A training scene is left out of the game with the preset's exclude filter.

## Error: A scene or script of the game makes arena copies, which are for training: their agents act at random in the exported game.
## Fix: Add the training scene to the preset's Exclude filter. In a game scene, place your game scene itself instead of copies.
const ARENA_COPIES := &"game_export.arena_copies"
## Every arena copies script starts like this, whatever its base.
const COPIES_SCRIPT := "path=\"res://addons/godot_rl/runtime/generated/rl_arena_copies"
const MADE_IN_CODE := "\\bextends\\s+RLArenaCopies|\\bRLArenaCopies\\w*\\s*\\.\\s*new\\s*\\("


func apply(contents: RLExportContents, report: Array[RLDiagnostic]) -> void:
	for path in contents.game_files([".tscn", ".tres"]):
		if contents.text(path).contains(COPIES_SCRIPT):
			_add(report, path, "Has arena copies")
	var made_in_code := RegEx.create_from_string(MADE_IN_CODE)
	for path in contents.game_files([".gd"]):
		var lines := contents.text(path).split("\n")
		for i in lines.size():
			if made_in_code.search(lines[i].get_slice("#", 0)) != null:
				_add(report, "%s:%d" % [path, i + 1], "Makes arena copies")


static func _add(report: Array[RLDiagnostic], place: String, what: String) -> void:
	report.append(RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, ARENA_COPIES, place,
			"%s (RLArenaCopies), which are for training. In the exported game their agents act at random." % what))
