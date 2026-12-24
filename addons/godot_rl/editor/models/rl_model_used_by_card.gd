@tool
class_name RLModelUsedByCard
extends RLModelCard
## What uses the model: each behavior file or scene that holds it with its mode, and the agents that play it. A behavior
## whose decision period differs from the one the model was trained at is marked as a warning.

const RLModelUser := preload("res://addons/godot_rl/editor/common/model_user.gd")

const AGENTS := "Agents"
const NOT_USED := "Not used"
const NOT_IN_PROJECT := "Not in the project"
const MAX_LISTED_AGENTS := 6


func title() -> String:
	return "Used by"


func order() -> int:
	return 20


func show(details: RLModelDetails) -> void:
	grid.clear_rows()
	if not details.entry.is_in_project():
		grid.set_value(NOT_IN_PROJECT, "Export it to the project to use it")
		return
	if details.users.is_empty():
		grid.set_value(NOT_USED, "No behavior or scene holds it")
		return
	var agents := PackedStringArray()
	for user in details.users:
		_show_user(user, details)
		agents.append_array(user.agents)
	if not agents.is_empty():
		grid.set_value(AGENTS, _listed(agents))


func _show_user(user: RLModelUser, details: RLModelDetails) -> void:
	var caption := user.path.get_file()
	if grid.has_row(caption):
		caption = user.path.trim_prefix("res://")
	var mismatch := _decision_mismatch(user, details)
	grid.set_value(caption, user.summary(), mismatch.message if mismatch != null else user.path)
	grid.set_warning(caption, mismatch != null)


func _decision_mismatch(user: RLModelUser, details: RLModelDetails) -> RLDiagnostic:
	var training := details.info.model.header.training
	if training == null or user.decision_period == null:
		return null
	return training.mismatch_with(int(user.decision_period), details.info.path, user.decides_on_request)


func _listed(agents: PackedStringArray) -> String:
	var shown := agents.slice(0, MAX_LISTED_AGENTS)
	if agents.size() > MAX_LISTED_AGENTS:
		shown.append("and %d more" % (agents.size() - MAX_LISTED_AGENTS))
	return "\n".join(shown)
