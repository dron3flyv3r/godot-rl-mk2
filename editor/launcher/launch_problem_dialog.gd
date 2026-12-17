@tool
extends AcceptDialog
## A launch that did not run, told in words: why it could not start, or what kept its scene from running, each problem
## with the fix the advice (RLCheckAdvice) has for it. The scene check's findings have their own dialog. Preloaded, no
## class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const CheckAdvice := preload("res://addons/godot_rl/editor/launcher/check/check_advice.gd")
const LaunchLabels := preload("res://addons/godot_rl/editor/launcher/launch_labels.gd")

const TITLE := "Launch failed"
const FIX_PREFIX := "Fix: "
const WIDTH_IN_LINES := 36.0


func _init() -> void:
	name = &"GodotRLLaunchProblem"
	title = TITLE
	ok_button_text = "Close"
	dialog_autowrap = true


## Says `reason` and opens the dialog.
func show_reason(reason: String) -> void:
	title = TITLE
	dialog_text = reason
	_open()


## Says what kept the scene of `report` (the report of a launch that could not run) from running, and opens the dialog.
func show_report(report: RLSceneCheckReport) -> void:
	var paragraphs := PackedStringArray()
	for diagnostic in report.diagnostics:
		var paragraph := diagnostic.message
		var fix := CheckAdvice.for_diagnostic(diagnostic)
		if not fix.is_empty():
			paragraph += "\n" + FIX_PREFIX + fix
		paragraphs.append(paragraph)
	title = "%s: %s" % [TITLE, LaunchLabels.scene_name(report.scene)] if not report.scene.is_empty() else TITLE
	dialog_text = "\n\n".join(paragraphs)
	_open()


func _open() -> void:
	popup_centered(Vector2i(int(RLTheme.line_height(get_label(), WIDTH_IN_LINES)), 0))
