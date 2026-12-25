@tool
class_name RLPresetRule
extends RLExportRule
## Leaves the editor's part of GodotRL out of the game, and adds the scripts to a preset that exports only chosen scenes:
## Godot takes along what a scene depends on, but not a script that is found by its class_name, and the game would not load.

const EDITOR_PART: PackedStringArray = ["addons/godot_rl/editor/*", "addons/godot_rl/plugin.gd", "addons/godot_rl/plugin.cfg"]
const SCRIPTS := "*.gd"


func apply(contents: RLExportContents, _report: Array[RLDiagnostic]) -> void:
	var file := ConfigFile.new()
	if file.parse(contents.text(RLExportPreset.FILE)) != OK:
		return
	var preset := contents.preset
	file.set_value(preset.section, "exclude_filter", _joined(preset.exclude_filter, EDITOR_PART))
	if RLExportPreset.FILTERS_OF_CHOSEN.has(preset.export_filter):
		file.set_value(preset.section, "include_filter", _joined(preset.include_filter, [SCRIPTS]))
	contents.set_text(RLExportPreset.FILE, file.encode_to_text())


static func _joined(filter: String, more: PackedStringArray) -> String:
	return ", ".join(PackedStringArray([filter]) + more if not filter.strip_edges().is_empty() else more)
