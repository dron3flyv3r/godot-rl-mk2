@tool
extends RLPlan
## What the Export dialog does when confirmed, as data: save one model of a run as a file, or the whole run as a zip
## archive, at a path outside the project. It never writes under res:// and never touches a behavior (that is the Use
## Model dialog's UseModelPlan). perform() returns the problems; none means the file was written. Preloaded, no
## class_name.

const ModelCopy := preload("res://addons/godot_rl/editor/models/model_copy.gd")
const RLRunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")

## Error: The model file could not be written.
## Fix: Check that the target folder exists and can be written, then export again.
const MODEL_NOT_SAVED := &"export.model_not_saved"
## Error: The archive of a run could not be written.
## Fix: Check that the target folder exists and can be written, then export again.
const ARCHIVE_FAILED := &"export.archive_failed"
const ARCHIVE_EXTENSION := ".zip"

enum Save {
	## One model of the run, as a .rlmodel file.
	MODEL_FILE,
	## The run's folder, as a .zip archive.
	WHOLE_RUN,
}

var run: RLRunFolder
var save := Save.MODEL_FILE
## The run's model file to save (for MODEL_FILE).
var model_path := ""
## Where to write the file: a .rlmodel for MODEL_FILE, a .zip for WHOLE_RUN.
var target_path := ""
## Whether the archive holds the run's checkpoints (for WHOLE_RUN).
var include_checkpoints := false


## Why the plan cannot run (no target, a relative target, a target in the project, the wrong kind of file); empty when it
## can.
func problem() -> String:
	if target_path.is_empty():
		return "Choose where to save the file."
	if not target_path.is_absolute_path():
		return "Give the whole path of the file (it starts with / or a drive letter), not one relative to the project."
	if is_in_project(target_path):
		return "Export saves outside the project. To use the model in this project, use Use Model."
	if save == Save.MODEL_FILE:
		return "" if model_path != "" and target_path.ends_with(RLRunFolder.MODEL_EXTENSION) else "A model is saved as a %s file." % RLRunFolder.MODEL_EXTENSION
	return "" if run != null and target_path.ends_with(ARCHIVE_EXTENSION) else "The run is saved as a %s file." % ARCHIVE_EXTENSION


func perform(_context: RLEditorContext) -> Array[RLDiagnostic]:
	var problems: Array[RLDiagnostic] = []
	var code := MODEL_NOT_SAVED if save == Save.MODEL_FILE else ARCHIVE_FAILED
	var refusal := problem()
	if not refusal.is_empty():
		problems.append(RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, code, target_path, refusal))
		return problems
	if save == Save.MODEL_FILE:
		var error := ModelCopy.copy(model_path, target_path)
		if error != OK:
			problems.append(RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, code, target_path, "Could not save the model: %s." % error_string(error)))
	else:
		_write_archive(problems)
	return problems


## Whether `path` is a path of the project: a res:// path, or one of the file system under the project's folder.
static func is_in_project(path: String) -> bool:
	if path.begins_with("res://"):
		return true
	var project := ProjectSettings.globalize_path("res://").trim_suffix("/") + "/"
	return (ProjectSettings.globalize_path(path).simplify_path().trim_suffix("/") + "/").begins_with(project)


## The first of `candidates` that is a whole path outside the project, where an export goes unless the user types a
## place; empty when there is none. A system folder the platform does not know comes back as "" or ".", which is the
## project's own folder to the editor.
static func first_folder_outside_project(candidates: PackedStringArray) -> String:
	for candidate in candidates:
		if not candidate.is_empty() and candidate.is_absolute_path() and not is_in_project(candidate):
			return candidate
	return ""


## Where an export goes unless the user types a place: the Documents folder, else the home folder, else the editor's own
## data folder.
static func default_folder() -> String:
	return first_folder_outside_project(PackedStringArray([
		OS.get_system_dir(OS.SYSTEM_DIR_DOCUMENTS),
		OS.get_environment("HOME"),
		OS.get_environment("USERPROFILE"),
		OS.get_user_data_dir(),
	]))


## The run's folder as <run folder>/<behavior folder>/..., the layout of a runs folder, so unpacking the archive into
## another project's runs folder adds the run there.
func _write_archive(problems: Array[RLDiagnostic]) -> void:
	var packer := ZIPPacker.new()
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(target_path).get_base_dir())
	var error := packer.open(ProjectSettings.globalize_path(target_path))
	if error != OK:
		problems.append(RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, ARCHIVE_FAILED, target_path, "Could not write the archive: %s." % error_string(error)))
		return
	var prefix := "%s/%s" % [run.path.get_base_dir().get_file(), run.path.get_file()]
	for file in archive_files(run, include_checkpoints):
		packer.start_file(prefix.path_join(file))
		packer.write_file(FileAccess.get_file_as_bytes(run.path.path_join(file)))
		packer.close_file()
	packer.close()


## The files of the run's folder an archive holds (paths relative to the folder), checkpoints only when asked.
static func archive_files(run_: RLRunFolder, with_checkpoints: bool) -> PackedStringArray:
	var files := PackedStringArray()
	_collect(run_.path, "", with_checkpoints, files)
	return files


static func _collect(root: String, relative: String, with_checkpoints: bool, files: PackedStringArray) -> void:
	var folder := root.path_join(relative)
	for file in DirAccess.get_files_at(folder):
		files.append(relative.path_join(file))
	for sub in DirAccess.get_directories_at(folder):
		if relative.is_empty() and sub == RLRunFolder.CHECKPOINTS and not with_checkpoints:
			continue
		_collect(root, relative.path_join(sub), with_checkpoints, files)


## Sum of the file sizes of `files` (relative to the run folder).
static func total_size(run_: RLRunFolder, files: PackedStringArray) -> int:
	var total := 0
	for file in files:
		var handle := FileAccess.open(run_.path.path_join(file), FileAccess.READ)
		if handle != null:
			total += handle.get_length()
	return total
