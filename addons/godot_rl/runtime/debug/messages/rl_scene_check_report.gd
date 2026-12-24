@tool
class_name RLSceneCheckReport
extends RLDebugReport
## The result of a preflight (the scene check): the scene ran its ticks with random actions; it passed when nothing
## reported an error. Sent once when the preflight ends.

## True when no diagnostic is an error.
var passed := false
var scene := ""
var ticks := 0
## Agents that took part, and the steps they closed.
var agents := 0
var steps := 0
var behaviors := PackedStringArray()
var diagnostics: Array[RLDiagnostic] = []


func id() -> StringName:
	return &"scene_check"


func error_count() -> int:
	return count_of(RLDiagnostic.RLSeverity.ERROR)


func warning_count() -> int:
	return count_of(RLDiagnostic.RLSeverity.WARNING)


func count_of(severity: RLDiagnostic.RLSeverity) -> int:
	var count := 0
	for diagnostic in diagnostics:
		if diagnostic.severity == severity:
			count += 1
	return count


func has_code(code: StringName) -> bool:
	for diagnostic in diagnostics:
		if diagnostic.code == code:
			return true
	return false
