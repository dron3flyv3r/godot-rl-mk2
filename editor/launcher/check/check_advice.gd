@tool
extends RefCounted
## The fix for a scene check's diagnostic: the advice (RLCheckAdvice) that answers for its code, found once among the
## project's global classes. A code two kinds answer for goes to the first by script path. Preloaded, no class_name.

const GlobalClasses := preload("res://addons/godot_rl/runtime/global_classes.gd")

static var _by_code := {}
static var _indexed := false


## How to fix `diagnostic`; empty when no advice answers for its code.
static func for_diagnostic(diagnostic: RLDiagnostic) -> String:
	_index()
	var advice: RLCheckAdvice = _by_code.get(diagnostic.code)
	return advice.how_to_fix(diagnostic) if advice != null else ""


static func _index() -> void:
	if _indexed:
		return
	_indexed = true
	for script in GlobalClasses.extending(&"RLCheckAdvice"):
		var advice: RLCheckAdvice = script.new()
		for code in advice.codes():
			if not _by_code.has(code):
				_by_code[code] = advice
