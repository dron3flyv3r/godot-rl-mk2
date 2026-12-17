@tool
extends RefCounted
## What the Export / Use model dialog does when confirmed, as data: put a model file into the project (a copy of a
## run's model, or none when the model is already there), optionally make a behavior play it in Inference mode (an
## undoable edit of the behavior resource, saved afterwards), and optionally write the run's folder as a zip archive.
## perform() returns the problems; none means everything asked for was done. Preloaded, no class_name.

const RunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const BehaviorSave := preload("res://addons/godot_rl/editor/models/behavior_save.gd")

## Error: The model could not be copied into the project.
## Fix: Check that the target folder exists and can be written, then try again.
const COPY_FAILED := &"export.copy_failed"
## Error: The behavior to give the model to cannot be loaded.
## Fix: Pick an existing behavior file (.tres) in the Use Model dialog.
const BEHAVIOR_UNREADABLE := &"export.behavior_unreadable"
## Error: Use Model set the model on the behavior, but the behavior file could not be saved.
## Fix: Check that the behavior file can be written (not read-only), then use the model again.
const BEHAVIOR_NOT_SAVED := &"export.behavior_not_saved"
## Error: The archive of a run could not be written.
## Fix: Check that the target folder exists and can be written, then export again.
const ARCHIVE_FAILED := &"export.archive_failed"
const MODEL_EXTENSION := ".rlmodel"
const IMPORT_EXTENSION := ".import"

## The model file to put in the project: a run's model, or a model already in the project.
var model_path := ""
## Where the model is in the project afterwards (res://...rlmodel); the same as model_path for a model already there.
var target_path := ""
## The run the model came from, for the archive; null for a model of the project.
var run: RunFolder
## The RLBehavior file to switch to this model in Inference mode; empty for none.
var behavior_path := ""
## Where to write the run's archive (.zip); empty for none.
var archive_path := ""
var include_checkpoints := false


func copies_the_model() -> bool:
	return target_path != model_path


## Why the plan cannot run (a target outside the project, an archive without a run or not a .zip); empty when it can.
func problem() -> String:
	if not target_path.begins_with("res://") or not target_path.ends_with(MODEL_EXTENSION):
		return "The model goes to a res:// path ending in %s." % MODEL_EXTENSION
	if not archive_path.is_empty() and (run == null or not archive_path.ends_with(".zip")):
		return "The archive is a .zip file of a run."
	return ""


func perform(context: RLEditorContext) -> Array[RLDiagnostic]:
	var problems: Array[RLDiagnostic] = []
	if copies_the_model():
		if not _copy_model(problems):
			return problems
		_import(context)
	if not behavior_path.is_empty():
		var model := _model_resource(problems)
		if model != null:
			_use_for_behavior(context, model, problems)
	if not archive_path.is_empty():
		_write_archive(problems)
	return problems


func _copy_model(problems: Array[RLDiagnostic]) -> bool:
	var target := ProjectSettings.globalize_path(target_path)
	DirAccess.make_dir_recursive_absolute(target.get_base_dir())
	var error := DirAccess.copy_absolute(ProjectSettings.globalize_path(model_path), target) if FileAccess.file_exists(model_path) else ERR_FILE_NOT_FOUND
	if error != OK:
		problems.append(RLDiagnostic.make(RLDiagnostic.Severity.ERROR, COPY_FAILED, target_path, "Could not copy the model: %s." % error_string(error)))
		return false
	return true


## Has the editor import the copied file (it makes the .import file and the imported resource).
func _import(context: RLEditorContext) -> void:
	context.import_files(PackedStringArray([target_path]))


## The model in the project as a resource: the imported one when the file has been imported, else read from the file.
func _model_resource(problems: Array[RLDiagnostic]) -> RLModel:
	if FileAccess.file_exists(target_path + IMPORT_EXTENSION):
		var imported := ResourceLoader.load(target_path, "", ResourceLoader.CACHE_MODE_REPLACE) as RLModel
		if imported != null:
			return imported
	var model := RLModel.load_file(target_path, problems)
	if model != null:
		model.take_over_path(target_path)
	return model


func _use_for_behavior(context: RLEditorContext, model: RLModel, problems: Array[RLDiagnostic]) -> void:
	var behavior := ResourceLoader.load(behavior_path) as RLBehavior if ResourceLoader.exists(behavior_path) else null
	if behavior == null:
		problems.append(RLDiagnostic.make(RLDiagnostic.Severity.ERROR, BEHAVIOR_UNREADABLE, behavior_path, "The behavior cannot be loaded."))
		return
	var saved := _assign(context, behavior, model)
	if saved.error != OK:
		problems.append(RLDiagnostic.make(RLDiagnostic.Severity.ERROR, BEHAVIOR_NOT_SAVED, behavior_path, "The behavior was changed but not saved: %s." % error_string(saved.error)))
	context.inspect(behavior)


## Sets the behavior's model and mode and saves the file: one undo step of the editor's history when there is an editor,
## and undoing or redoing it saves the file again, so the disk follows the history. Returns the save.
func _assign(context: RLEditorContext, behavior: RLBehavior, model: RLModel) -> BehaviorSave:
	var saved := BehaviorSave.new(behavior)
	var undo_redo := context.undo_redo()
	if undo_redo == null:
		behavior.model = model
		behavior.mode = RLBehavior.BehaviorMode.INFERENCE
		saved.save()
		return saved
	undo_redo.create_action("Use %s for %s" % [target_path.get_file(), behavior.get_display_name()])
	undo_redo.add_do_property(behavior, &"model", model)
	undo_redo.add_do_property(behavior, &"mode", RLBehavior.BehaviorMode.INFERENCE)
	undo_redo.add_do_method(saved, &"save")
	undo_redo.add_do_reference(saved)
	undo_redo.add_undo_property(behavior, &"model", behavior.model)
	undo_redo.add_undo_property(behavior, &"mode", behavior.mode)
	undo_redo.add_undo_method(saved, &"save")
	undo_redo.commit_action()
	return saved


## The run's folder as <run folder>/<behavior folder>/..., the layout of a runs folder, so unpacking the archive into
## another project's runs folder adds the run there.
func _write_archive(problems: Array[RLDiagnostic]) -> void:
	var packer := ZIPPacker.new()
	var error := packer.open(ProjectSettings.globalize_path(archive_path))
	if error != OK:
		problems.append(RLDiagnostic.make(RLDiagnostic.Severity.ERROR, ARCHIVE_FAILED, archive_path, "Could not write the archive: %s." % error_string(error)))
		return
	var prefix := "%s/%s" % [run.path.get_base_dir().get_file(), run.path.get_file()]
	for file in archive_files(run, include_checkpoints):
		packer.start_file(prefix.path_join(file))
		packer.write_file(FileAccess.get_file_as_bytes(run.path.path_join(file)))
		packer.close_file()
	packer.close()


## The files of the run's folder an archive holds (paths relative to the folder), checkpoints only when asked.
static func archive_files(run_: RunFolder, with_checkpoints: bool) -> PackedStringArray:
	var files := PackedStringArray()
	_collect(run_.path, "", with_checkpoints, files)
	return files


static func _collect(root: String, relative: String, with_checkpoints: bool, files: PackedStringArray) -> void:
	var folder := root.path_join(relative)
	for file in DirAccess.get_files_at(folder):
		files.append(relative.path_join(file))
	for sub in DirAccess.get_directories_at(folder):
		if relative.is_empty() and sub == RunFolder.CHECKPOINTS and not with_checkpoints:
			continue
		_collect(root, relative.path_join(sub), with_checkpoints, files)


## Sum of the file sizes of `files` (relative to the run folder).
static func total_size(run_: RunFolder, files: PackedStringArray) -> int:
	var total := 0
	for file in files:
		var handle := FileAccess.open(run_.path.path_join(file), FileAccess.READ)
		if handle != null:
			total += handle.get_length()
	return total
