@tool
class_name RLModelTrainedAtCard
extends RLModelCard
## How often the model was trained to decide: decisions per second, the decision period in physics ticks and whether the
## agents repeated their action between decisions. Agents should decide at the same rate to play it well.

const NumberText := preload("res://addons/godot_rl/editor/models/number_text.gd")

const DECISION_RATE := "Trained at"
const DECISION_PERIOD := "Decision period"
const REPEAT_ACTIONS := "Repeat actions"
const NOT_RECORDED := "not recorded"
const WHEN_ASKED := "when the game asks"


func title() -> String:
	return "Decision rate"


func order() -> int:
	return 20


func row() -> int:
	return 1


func show(details: RLModelDetails) -> void:
	var info := details.info
	if info.decision_period == null:
		grid.set_value(DECISION_RATE, NOT_RECORDED)
		grid.set_value(DECISION_PERIOD, NOT_RECORDED)
		grid.set_value(REPEAT_ACTIONS, NOT_RECORDED)
		return
	if info.on_request:
		grid.set_value(DECISION_RATE, WHEN_ASKED)
		grid.set_value(DECISION_PERIOD, WHEN_ASKED)
		grid.set_value(REPEAT_ACTIONS, "no")
		return
	grid.set_value(DECISION_RATE, "%s decisions/s" % NumberText.compact(float(info.decisions_per_second)))
	grid.set_value(DECISION_PERIOD, "every physics tick" if int(info.decision_period) == 1 else "every %d physics ticks" % int(info.decision_period))
	grid.set_value(REPEAT_ACTIONS, "yes" if info.repeat_actions else "no")
