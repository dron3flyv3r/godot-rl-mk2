@tool
class_name RLExportPreset
extends RefCounted
## One of the project's export presets, as Godot's Export window saved it (export_presets.cfg).

const FILE := "res://export_presets.cfg"
const SECTION := "preset."
const FILTER_ALL_BUT_CHOSEN := "exclude"
## The filters that export only what the user chose, and what that depends on.
const FILTERS_OF_CHOSEN: PackedStringArray = ["scenes", "resources"]

## The preset's section in the file, such as "preset.0".
var section := ""
var name := ""
var platform := ""
## Where the game goes: absolute, or relative to the project.
var export_path := ""
var export_filter := ""
var export_files := PackedStringArray()
var include_filter := ""
var exclude_filter := ""


## The presets in the text of an export_presets.cfg, in its order.
static func read_all(text: String) -> Array[RLExportPreset]:
	var file := ConfigFile.new()
	var presets: Array[RLExportPreset] = []
	if file.parse(text) != OK:
		return presets
	for section_ in file.get_sections():
		if section_.begins_with(SECTION) and not section_.ends_with(".options"):
			presets.append(_read(file, section_))
	return presets


static func _read(file: ConfigFile, section_: String) -> RLExportPreset:
	var preset := RLExportPreset.new()
	preset.section = section_
	for key in ["name", "platform", "export_path", "export_filter", "export_files", "include_filter", "exclude_filter"]:
		preset.set(key, file.get_value(section_, key, preset.get(key)))
	return preset


## True for a file the preset leaves out of the game: by its exclude filter, or by hand.
func excludes(path: String) -> bool:
	return export_filter == FILTER_ALL_BUT_CHOSEN and export_files.has(path) or _matches(exclude_filter, path)


## True for a file the preset's include filter adds to the game.
func includes(path: String) -> bool:
	return _matches(include_filter, path)


## True when the preset exports only the files the user chose, and what those depend on.
func exports_chosen() -> bool:
	return FILTERS_OF_CHOSEN.has(export_filter)


static func _matches(filter: String, path: String) -> bool:
	for pattern in filter.split(",", false):
		var wanted := pattern.strip_edges()
		if path.matchn(wanted) or path.trim_prefix("res://").matchn(wanted):
			return true
	return false


## Where the game goes, as an absolute path; empty when the preset does not say.
func target(project_root: String) -> String:
	if export_path.is_empty() or export_path.is_absolute_path() and not export_path.begins_with("res://"):
		return export_path
	return ProjectSettings.globalize_path(project_root).path_join(export_path.trim_prefix("res://")).simplify_path()
