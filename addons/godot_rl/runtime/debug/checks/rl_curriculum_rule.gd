@tool
# docs: internal
class_name RLCurriculumRule
extends RLSceneCheckRule
## One passed line per behavior that trains under a curriculum: how many lessons it has, and that its lessons fit the
## parameter script (a session counts lessons only once every lesson value names a parameter of the script and fits its
## kind; a curriculum that does not fit reports its own errors and no lessons).

## Info: The scene check's summary of a behavior's curriculum: its lessons, and that its parameters match the parameter
## script.
## Fix: Nothing to fix: it is a summary line.
const SUMMARY := &"scene_check.curriculum"


func order() -> int:
	return 40


func finish(status: RefCounted, check: RLSceneCheck) -> void:
	if status == null:
		return
	for session in status.sessions:
		var lessons: int = (session.section(RLRunProgress) as RLRunProgress).lessons
		if lessons > 0:
			check.add(RLDiagnostic.make(RLDiagnostic.RLSeverity.INFO, SUMMARY, session.behavior,
					"%s: curriculum with %d lesson%s, parameters match the parameter script" % [session.behavior, lessons, "" if lessons == 1 else "s"]))
