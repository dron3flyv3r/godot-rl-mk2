@tool
class_name RLLatestModelKind
extends RLSingleFileModelKind
## The model as the run left it, or as it is now while the run trains.

const NumberText := preload("res://addons/godot_rl/editor/models/number_text.gd")


func id() -> StringName:
	return &"latest"


func label() -> String:
	return "Latest model"


func file_name() -> String:
	return RunFolder.MODEL


func order() -> int:
	return 0


func export_order() -> int:
	return 30


func is_listed_from_runs() -> bool:
	return true


func short_name() -> String:
	return "latest"


func files_caption() -> String:
	return "Model"


func export_suffix(_model: RunModel) -> String:
	return "_latest"


func list_detail(run: RunFolder, model: RunModel) -> String:
	return "%s · training" % short_name() if run.is_running() else super(run, model)


func choice_detail(run: RunFolder) -> String:
	return "reward %s" % NumberText.reward((run.section(RLRunProgress) as RLRunProgress).reward)


func choice_explanation(run: RunFolder) -> String:
	var steps := NumberText.grouped((run.section(RLRunProgress) as RLRunProgress).steps)
	return "So far, %s steps" % steps if run.is_running() else "End of training, %s steps" % steps
