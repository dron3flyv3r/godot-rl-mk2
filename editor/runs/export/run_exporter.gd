@tool
extends RefCounted
## What exporting a run does on disk: copies a model file into the project (making its folders), and packs a run's files
## into a zip archive to share or to open in another project. Preloaded, no class_name.

const RunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")

const COPY_FAILED := &"export.copy_failed"
const ARCHIVE_FAILED := &"export.archive_failed"


## Copies `source` to `destination`; the destination's folders are made. Returns a diagnostic when it failed, else null.
static func copy_model(source: String, destination: String) -> RLDiagnostic:
	var made := DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(destination.get_base_dir()))
	if made != OK:
		return _failure(COPY_FAILED, destination, "Could not make the folder: %s." % error_string(made))
	var copied := DirAccess.copy_absolute(source, destination)
	if copied != OK:
		return _failure(COPY_FAILED, destination, "Could not copy %s: %s." % [source.get_file(), error_string(copied)])
	return null


## The files an archive of `run` holds, as paths inside the archive (the run folder's name first) -> file on disk.
static func archive_files(run: RunFolder, include_checkpoints: bool) -> Dictionary:
	var files := {}
	var root := run.run_path().get_file()
	_collect(run.path, root.path_join(run.path.get_file()), include_checkpoints, files)
	var run_checkpoints := run.run_path().path_join(RunFolder.CHECKPOINTS)
	if include_checkpoints and DirAccess.dir_exists_absolute(run_checkpoints):
		_collect(run_checkpoints, root.path_join(RunFolder.CHECKPOINTS), true, files)
	return files


## The bytes the archive's files take before packing.
static func archive_size(run: RunFolder, include_checkpoints: bool) -> int:
	var total := 0
	var files := archive_files(run, include_checkpoints)
	for source in files.values():
		var file := FileAccess.open(source, FileAccess.READ)
		if file != null:
			total += file.get_length()
	return total


## Writes the zip; returns a diagnostic when it failed, else null.
static func write_archive(run: RunFolder, zip_path: String, include_checkpoints: bool) -> RLDiagnostic:
	var made := DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(zip_path.get_base_dir()))
	if made != OK:
		return _failure(ARCHIVE_FAILED, zip_path, "Could not make the folder: %s." % error_string(made))
	var packer := ZIPPacker.new()
	var opened := packer.open(zip_path)
	if opened != OK:
		return _failure(ARCHIVE_FAILED, zip_path, "Could not write the archive: %s." % error_string(opened))
	var files := archive_files(run, include_checkpoints)
	for inside in files:
		packer.start_file(inside)
		packer.write_file(FileAccess.get_file_as_bytes(files[inside]))
		packer.close_file()
	packer.close()
	return null


static func _collect(folder: String, inside: String, include_checkpoints: bool, files: Dictionary) -> void:
	for file in DirAccess.get_files_at(folder):
		if not file.ends_with(".import"):
			files[inside.path_join(file)] = folder.path_join(file)
	for sub in DirAccess.get_directories_at(folder):
		if sub != RunFolder.CHECKPOINTS or include_checkpoints:
			_collect(folder.path_join(sub), inside.path_join(sub), include_checkpoints, files)


static func _failure(code: StringName, path: String, message: String) -> RLDiagnostic:
	return RLDiagnostic.make(RLDiagnostic.Severity.ERROR, code, path, message)
