@tool
class_name RLProjectSettingsRule
extends RLExportRule
## Takes what needs .NET out of the project settings: the C# feature, the .NET section and editor plugins written in C#.

const FILE := "res://project.godot"
const CSHARP_FEATURE := "C#"


func apply(contents: RLExportContents, _report: Array[RLDiagnostic]) -> void:
	var file := ConfigFile.new()
	if file.parse(contents.text(FILE)) != OK:
		return
	var features := PackedStringArray(file.get_value("application", "config/features", PackedStringArray()))
	if features.has(CSHARP_FEATURE):
		features.remove_at(features.find(CSHARP_FEATURE))
		file.set_value("application", "config/features", features)
	if file.has_section("dotnet"):
		file.erase_section("dotnet")
	if file.has_section_key("editor_plugins", "enabled"):
		var enabled := PackedStringArray(file.get_value("editor_plugins", "enabled"))
		file.set_value("editor_plugins", "enabled",
				PackedStringArray(Array(enabled).filter(func(plugin: String) -> bool: return not _is_csharp(contents, plugin))))
	contents.set_text(FILE, file.encode_to_text())


static func _is_csharp(contents: RLExportContents, plugin: String) -> bool:
	var file := ConfigFile.new()
	return file.parse(contents.text(plugin)) == OK and String(file.get_value("plugin", "script", "")).ends_with(".cs")
