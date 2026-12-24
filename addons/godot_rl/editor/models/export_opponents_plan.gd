@tool
extends RLPlan
## What the Export opponents dialog does when confirmed, as data: copy the models of the chosen versions into the project and
## save an RLModelSet of them. perform() returns the problems; none means everything was written. Preloaded, no class_name.

const ModelCopy := preload("res://addons/godot_rl/editor/models/model_copy.gd")
const ProjectModel := preload("res://addons/godot_rl/editor/models/project_model.gd")
const RLRunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")

## Error: An opponent's model could not be copied into the project.
## Fix: Check that the target folder can be written. A run that is still training may have replaced the version: export again.
const COPY_FAILED := &"export_opponents.copy_failed"
## Error: The model set could not be saved.
## Fix: Check that the target folder can be written, then export again.
const NOT_SAVED := &"export_opponents.not_saved"
const SET_EXTENSION := ".tres"


## A version to export, under the name the game shows.
class RLExportChoice:
	var version: RLRunSelfPlay.RLVersion
	var label := ""


	func _init(version_: RLRunSelfPlay.RLVersion, label_: String) -> void:
		version = version_
		label = label_


## The folder the versions' folders are relative to.
var run_path := ""
var behaviors := PackedStringArray()
var choices: Array[RLExportChoice] = []
## Where the RLModelSet goes (res://...tres); its models go beside it.
var target_path := ""


func problem() -> String:
	if choices.is_empty():
		return "Choose at least one version."
	if not target_path.begins_with("res://") or not target_path.ends_with(SET_EXTENSION):
		return "The model set goes to a res:// path ending in %s." % SET_EXTENSION
	var names := {}
	for choice in choices:
		var name := file_part(choice.label)
		if name.is_empty():
			return "Give every chosen version a label."
		if names.has(name):
			return "Two versions have the label %s." % choice.label
		names[name] = true
		for behavior in behaviors:
			if not FileAccess.file_exists(source_of(choice, behavior)):
				return "Version %d is not there any more. A run that trains replaces its oldest versions." % choice.version.id
	return ""


func perform(context: RLEditorContext) -> Array[RLDiagnostic]:
	var problems: Array[RLDiagnostic] = []
	var copied := PackedStringArray()
	for choice in choices:
		for behavior in behaviors:
			var error := ModelCopy.copy(source_of(choice, behavior), target_of(choice, behavior))
			if error != OK:
				problems.append(RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, COPY_FAILED, target_of(choice, behavior),
						"Could not copy version %d: %s." % [choice.version.id, error_string(error)]))
				return problems
			copied.append(target_of(choice, behavior))
	context.import_files(copied)
	var made := _model_set(problems)
	if not problems.is_empty():
		return problems
	var saved := ResourceSaver.save(made, target_path)
	if saved != OK:
		problems.append(RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, NOT_SAVED, target_path, "Could not save the model set: %s." % error_string(saved)))
		return problems
	made.take_over_path(target_path)
	context.scan_files()
	context.inspect(made)
	return problems


func source_of(choice: RLExportChoice, behavior: String) -> String:
	return run_path.path_join(choice.version.folder).path_join(behavior + RLRunFolder.MODEL_EXTENSION)


func target_of(choice: RLExportChoice, behavior: String) -> String:
	return target_path.get_base_dir().path_join("%s_%s%s" % [behavior, file_part(choice.label), RLRunFolder.MODEL_EXTENSION])


## The files the export would write over.
func replaced_files() -> PackedStringArray:
	var replaced := PackedStringArray()
	if FileAccess.file_exists(target_path):
		replaced.append(target_path)
	for choice in choices:
		for behavior in behaviors:
			if FileAccess.file_exists(target_of(choice, behavior)):
				replaced.append(target_of(choice, behavior))
	return replaced


## The label as a part of a file name ("Very hard": "very_hard").
static func file_part(label: String) -> String:
	return label.strip_edges().to_lower().replace(" ", "_").validate_filename()


func _model_set(problems: Array[RLDiagnostic]) -> RLModelSet:
	var made := RLModelSet.new()
	var weakest_first := choices.duplicate()
	weakest_first.sort_custom(func(a: RLExportChoice, b: RLExportChoice) -> bool: return a.version.rating < b.version.rating)
	for choice: RLExportChoice in weakest_first:
		var entry := RLModelSetEntry.new()
		entry.label = choice.label.strip_edges()
		entry.rating = roundf(choice.version.rating)
		for behavior in behaviors:
			var model := ProjectModel.at(target_of(choice, behavior), problems)
			if model != null:
				entry.models.append(model)
		made.entries.append(entry)
	return made
