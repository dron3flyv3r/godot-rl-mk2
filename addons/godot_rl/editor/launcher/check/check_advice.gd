@tool
extends RefCounted
## The fix for a diagnostic: the advice (RLCheckAdvice) that answers for its code, found once among the project's global
## classes, else the fix written beside the code's declaration (editor/generated/diagnostic_fixes.gd). A code two kinds
## answer for goes to the first by script path. Preloaded, no class_name.

const GlobalClasses := preload("res://addons/godot_rl/runtime/global_classes.gd")
const DiagnosticFixes := preload("res://addons/godot_rl/editor/generated/diagnostic_fixes.gd")

static var _by_code := {}
static var _indexed := false


## How to fix `diagnostic`; empty when neither an advice nor the code's declaration says.
static func for_diagnostic(diagnostic: RLDiagnostic) -> String:
	_index()
	var advice: RLCheckAdvice = _by_code.get(diagnostic.code)
	return advice.how_to_fix(diagnostic) if advice != null else DiagnosticFixes.FIXES.get(diagnostic.code, "")


static func _index() -> void:
	if _indexed:
		return
	_indexed = true
	for script in GlobalClasses.of_kind(RLCheckAdvice):
		var advice: RLCheckAdvice = script.new()
		for code in advice.codes():
			if not _by_code.has(code):
				_by_code[code] = advice
