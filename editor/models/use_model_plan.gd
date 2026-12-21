@tool
extends RLPlan
## What the Use Model dialog does when confirmed, as data: put a model file next to the behavior's models (a copy of a
## run's model; none when the model is in the project already), then make the behavior play it in Inference mode, an
## undoable edit of the behavior resource that is saved afterwards. perform() returns the problems; none means
## everything was done. Preloaded, no class_name.

const BehaviorSave := preload("res://addons/godot_rl/editor/models/behavior_save.gd")
const ModelCopy := preload("res://addons/godot_rl/editor/models/model_copy.gd")
const RunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const RunModel := preload("res://addons/godot_rl/editor/common/run_model.gd")

## Error: The model could not be copied into the project.
## Fix: Check that the target folder exists and can be written, then try again.
const COPY_FAILED := &"use_model.copy_failed"
## Error: The behavior to give the model to cannot be loaded.
## Fix: Pick an existing behavior file (.tres) in the Use Model dialog.
const BEHAVIOR_UNREADABLE := &"use_model.behavior_unreadable"
## Error: Use Model set the model on the behavior, but the behavior file could not be saved.
## Fix: Check that the behavior file can be written (not read-only), then use the model again.
const BEHAVIOR_NOT_SAVED := &"use_model.behavior_not_saved"
const MODELS_FOLDER := "models"
const IMPORT_EXTENSION := ".import"

## The model file to use: a run's model, or a model already in the project.
var model_path := ""
## Where the model is in the project afterwards (res://...rlmodel); the same as model_path for a model already there.
var target_path := ""
## The RLBehavior file that plays the model.
var behavior_path := ""


## Where a run's model is copied for a behavior: next to the models the behavior plays now, else in a models folder
## beside the behavior file. The file is named after the run and the kind of model.
static func default_target(behavior_path_: String, run: RunFolder, model: RunModel) -> String:
	var name := run.run_name.validate_filename() if not run.run_name.is_empty() else "model"
	return models_folder_of(behavior_path_).path_join(name + model.kind.export_suffix(model) + RunFolder.MODEL_EXTENSION)


static func models_folder_of(behavior_path_: String) -> String:
	var behavior := ResourceLoader.load(behavior_path_) as RLBehavior if ResourceLoader.exists(behavior_path_) else null
	if behavior != null and behavior.model != null and behavior.model.resource_path.begins_with("res://"):
		return behavior.model.resource_path.get_base_dir()
	return behavior_path_.get_base_dir().path_join(MODELS_FOLDER)


func copies_the_model() -> bool:
	return target_path != model_path


## Why the plan cannot run (no behavior, a target that is not a model of the project); empty when it can.
func problem() -> String:
	if behavior_path.is_empty():
		return "Choose a behavior to use the model for."
	if not target_path.begins_with("res://") or not target_path.ends_with(RunFolder.MODEL_EXTENSION):
		return "The model goes to a res:// path ending in %s." % RunFolder.MODEL_EXTENSION
	return ""


func perform(context: RLEditorContext) -> Array[RLDiagnostic]:
	var problems: Array[RLDiagnostic] = []
	if copies_the_model():
		var error := ModelCopy.copy(model_path, target_path)
		if error != OK:
			problems.append(RLDiagnostic.make(RLDiagnostic.Severity.ERROR, COPY_FAILED, target_path, "Could not copy the model: %s." % error_string(error)))
			return problems
		context.import_files(PackedStringArray([target_path]))
	var model := _model_resource(problems)
	if model != null:
		_use_for_behavior(context, model, problems)
	return problems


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
