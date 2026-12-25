@tool
extends RefCounted
## Finds the standard (non-.NET) Godot of this editor's version, which makes the exports without .NET. Asks each program
## for its version, so call it when a dialog opens, not per frame. Preloaded, no class_name.

enum RLFit { FITS, NOT_FOUND, NOT_GODOT, HAS_DOTNET, OTHER_VERSION }

const NAMES: PackedStringArray = ["godot", "godot4"]
const MAC_APPS: PackedStringArray = ["/Applications/Godot.app/Contents/MacOS/Godot"]
const DOTNET_MARK := "mono"


## The program at `chosen` when it fits, else the first that does: on the PATH, then beside this editor. Empty: none.
static func find(chosen := "") -> String:
	for path in PackedStringArray([chosen]) + candidates():
		if not path.is_empty() and check(path) == RLFit.FITS:
			return path
	return ""


static func check(path: String) -> RLFit:
	if not FileAccess.file_exists(path):
		return RLFit.NOT_FOUND
	var output := []
	if OS.execute(path, ["--version"], output) != 0:
		return RLFit.NOT_GODOT
	return fit_of(output[0].strip_edges().get_slice("\n", 0), needed_version())


## Whether a program that says `version` can export for an editor of the version `needed`.
static func fit_of(version: String, needed: String) -> RLFit:
	if RegEx.create_from_string("^\\d+\\.\\d+").search(version) == null:
		return RLFit.NOT_GODOT
	if version.split(".").has(DOTNET_MARK):
		return RLFit.HAS_DOTNET
	return RLFit.FITS if version == needed or version.begins_with(needed + ".") else RLFit.OTHER_VERSION


## This editor's version as Godot writes it, without its build: "4.8.stable", "4.8.1.rc2".
static func needed_version() -> String:
	var info := Engine.get_version_info()
	var number := "%d.%d" % [info["major"], info["minor"]]
	if info["patch"] > 0:
		number += ".%d" % info["patch"]
	return "%s.%s" % [number, info["status"]]


static func candidates() -> PackedStringArray:
	var windows := OS.get_name() == "Windows"
	var found := PackedStringArray()
	for folder in OS.get_environment("PATH").split(";" if windows else ":", false):
		for name in NAMES:
			found.append(folder.path_join(name + (".exe" if windows else "")))
	var beside := OS.get_executable_path().get_base_dir()
	for file in DirAccess.get_files_at(beside):
		if file.to_lower().begins_with("godot") and not file.to_lower().contains(DOTNET_MARK) and _is_program(file, windows):
			found.append(beside.path_join(file))
	if OS.get_name() == "macOS":
		found.append_array(MAC_APPS)
	return PackedStringArray(Array(found).filter(FileAccess.file_exists))


static func _is_program(file: String, windows: bool) -> bool:
	return file.ends_with(".exe") if windows else file.get_extension().to_lower() not in ["zip", "txt", "png", "desktop", "tpz"]
