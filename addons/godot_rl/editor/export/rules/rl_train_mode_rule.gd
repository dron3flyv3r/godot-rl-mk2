@tool
class_name RLTrainModeRule
extends RLExportRule
## Warns about behaviors left in Train mode: without training, their agents act at random. Those inside a training scene (one
## with an RLAcademy) are left alone.

## Warning: A behavior of the game is in Train mode, so its agents act at random in the exported game.
## Fix: Set the behavior's Mode to Inference and give it a model. Leave it if only a training scene uses it.
const TRAIN_MODE := &"game_export.train_mode"
const BEHAVIOR := "res://addons/godot_rl/runtime/rl_behavior.gd"
const ACADEMY := "res://addons/godot_rl/runtime/training/rl_academy.gd"
const HOLDERS: PackedStringArray = ["resource", "sub_resource"]


func apply(contents: RLExportContents, report: Array[RLDiagnostic]) -> void:
	for path in contents.game_files([".tres", ".tscn"]):
		var text := contents.text(path)
		if text.contains(BEHAVIOR) and not text.contains(ACADEMY) and _trains(text):
			report.append(RLDiagnostic.make(RLDiagnostic.RLSeverity.WARNING, TRAIN_MODE, path,
					"Has a behavior in Train mode. In the exported game its agents act at random."))


## True when a behavior in the text of a scene or resource file is in Train mode, the mode a file does not store.
static func _trains(text: String) -> bool:
	var script_id := ""
	for section in ("\n" + text).split("\n[", false):
		var heading := section.get_slice("\n", 0)
		if heading.begins_with("ext_resource") and heading.contains("path=\"%s\"" % BEHAVIOR):
			script_id = heading.get_slice(" id=\"", 1).get_slice("\"", 0)
		elif heading.get_slice(" ", 0).trim_suffix("]") in HOLDERS and section.contains("\nscript = ExtResource(\"%s\")" % script_id):
			var mode := RegEx.create_from_string("\\nmode = (\\d+)").search(section)
			if mode == null or mode.get_string(1).to_int() == RLBehavior.BehaviorMode.TRAIN:
				return true
	return false
