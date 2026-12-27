@tool
class_name RLRecordingMaker
extends RLToolInputMaker
## "Record…": plays a scene with the page's model and writes what the agents see, for the tools that look at a recording.

const RLRecordDialog := preload("res://addons/godot_rl/editor/tools/makers/recording/record_dialog.gd")
const RLRecordPlan := preload("res://addons/godot_rl/editor/tools/makers/recording/record_plan.gd")
const RecordingFile := preload("res://addons/godot_rl/editor/tools/makers/recording/recording_file.gd")
const RLRunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")

## The id of the input kind of models (ModelNetworkInput in C#).
const MODEL_KIND := &"model"


func input_kind() -> StringName:
	return &"recording"


func button_text() -> String:
	return "Record…"


func tooltip() -> String:
	return "Play a scene and record what the agent sees."


func open(context: RLEditorContext, asked: RLToolInputAsk, begun: Callable) -> void:
	var models := _models(asked)
	var dialog := RLRecordDialog.new(context, asked, models, _chosen_model(asked, models))
	dialog.performed.connect(func(plan: RLRecordPlan) -> void:
		if begun.is_valid():
			begun.call(plan.job))
	dialog.open()


func file_of(asked: RLToolInputAsk, key: String) -> String:
	return asked.runs_folder().path_join(RecordingFile.FOLDER).path_join(key)


## Label by file: what the tool offers, else the models of the run or model the page is on.
static func _models(asked: RLToolInputAsk) -> Dictionary[String, String]:
	var models: Dictionary[String, String] = {}
	var input := asked.input_of(MODEL_KIND)
	if input != null:
		for candidate in input.candidates:
			models[asked.path_of(candidate.key)] = candidate.label
	elif not asked.model_path().is_empty():
		models[asked.model_path()] = asked.model_path().get_file().get_basename()
	else:
		var run: RLRunFolder = RLRunFolder.open(asked.run_folder())
		for model in run.models() if run != null else []:
			models[model.path] = model.label()
	return models


static func _chosen_model(asked: RLToolInputAsk, models: Dictionary[String, String]) -> String:
	var input := asked.input_of(MODEL_KIND)
	if input != null and not input.chosen.is_empty():
		return asked.path_of(input.chosen[0])
	return models.keys()[0] if not models.is_empty() else ""
