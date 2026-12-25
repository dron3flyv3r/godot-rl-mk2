@tool
extends RLPlan
## What the export dialog does when confirmed: start its export job. Preloaded, no class_name.

const StandardGodot := preload("res://addons/godot_rl/editor/export/standard_godot.gd")

const NO_PRESET := "Add a preset in Project > Export first."
const NO_GODOT := "Choose the standard Godot %s. The .NET editor cannot export without .NET, so that one does it in the background."
const FIX_ERRORS := "Fix the errors above first."

var job: RLExportJob
## What the job found when it last looked at the project.
var report: Array[RLDiagnostic] = []


func problem() -> String:
	if job.preset == null:
		return NO_PRESET
	if job.godot.is_empty():
		return NO_GODOT % StandardGodot.needed_version()
	return FIX_ERRORS if RLExportJob.has_error(report) else ""


## The project may have changed since the dialog looked at it, so the job looks again at what is saved now.
func perform(context: RLEditorContext) -> Array[RLDiagnostic]:
	context.save_before_running()
	report = job.inspect()
	var errors: Array[RLDiagnostic] = report.filter(func(entry: RLDiagnostic) -> bool: return entry.severity == RLDiagnostic.RLSeverity.ERROR)
	if errors.is_empty():
		job.start()
	return errors
