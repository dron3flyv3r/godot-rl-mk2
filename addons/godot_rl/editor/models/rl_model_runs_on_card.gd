@tool
class_name RLModelRunsOnCard
extends RLModelCard
## Which runtimes can play the model (GDScript, which is also the web runtime, and C#), its file format and what a
## decision costs in GDScript. A model GDScript cannot run is marked as a warning.

const RLModelInfo := preload("res://addons/godot_rl/editor/common/model_info.gd")

const GDSCRIPT := "GDScript / Web"
const CSHARP := "C#"
const FORMAT := "Format"
const DECISION_COST := "Decision cost"
const CANNOT_RUN := "cannot run in GDScript"


func title() -> String:
	return "Runs on"


func order() -> int:
	return 10


func show(details: RLModelDetails) -> void:
	var info := details.info
	if info.gdscript_verified:
		grid.set_value(GDSCRIPT, "verified, no .NET needed")
	else:
		grid.set_value(GDSCRIPT, _first_problem(info), "\n".join(info.gdscript_problems.map(func(p: RLDiagnostic) -> String: return p.message)))
	grid.set_warning(GDSCRIPT, not info.gdscript_verified)
	grid.set_value(CSHARP, "verified" if info.csharp_verified else "not verified by a run")
	grid.set_value(FORMAT, details.facts.format_label())
	grid.set_value(DECISION_COST, details.facts.decision_label())


func _first_problem(info: RLModelInfo) -> String:
	return info.gdscript_problems[0].message if not info.gdscript_problems.is_empty() else CANNOT_RUN
