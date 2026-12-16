@tool
class_name RLModelOriginCard
extends RLModelCard
## Where the model came from: the behavior, the run, when in the run it was saved, its mean reward and the curriculum
## lesson.

const NumberText := preload("res://addons/godot_rl/editor/models/number_text.gd")
const RunModel := preload("res://addons/godot_rl/editor/common/run_model.gd")

const NOT_RECORDED := "not recorded"
const SAVED_KIND_NAMES := {RunModel.ModelKind.LATEST: "latest", RunModel.ModelKind.BEST: "best"}


func title() -> String:
	return "Origin"


func show_model(details: ModelDetails) -> void:
	var info := details.info
	grid.set_value("Behavior", info.origin_behavior if not info.origin_behavior.is_empty() else NOT_RECORDED)
	grid.set_value("Run", info.origin_run if not info.origin_run.is_empty() else NOT_RECORDED)
	grid.set_value("Saved at", _saved_at(details))
	grid.set_value("Mean reward", NumberText.reward(info.origin_reward))
	grid.set_value("Lesson", details.lesson.label() if details.lesson != null else "no curriculum")


func _saved_at(details: ModelDetails) -> String:
	if details.info.origin_steps == null:
		return NOT_RECORDED
	var text := "%s steps" % NumberText.grouped(int(details.info.origin_steps))
	var run_model := details.entry.run_model
	if run_model != null and SAVED_KIND_NAMES.has(run_model.kind):
		text += " (%s)" % SAVED_KIND_NAMES[run_model.kind]
	return text
