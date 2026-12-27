@tool
extends AcceptDialog
## A launch that did not go well, told in words: what happened, how to fix it (RLCheckAdvice), the last output of the
## game's process, and the checkpoint to go on from. The scene check's findings have their own dialog. Preloaded, no
## class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const RLLauncherStatus := preload("res://addons/godot_rl/editor/common/launcher_status.gd")
const RLProcessOutput := preload("res://addons/godot_rl/editor/common/process_output.gd")
const CheckAdvice := preload("res://addons/godot_rl/editor/launcher/check/check_advice.gd")
const OutputBox := preload("res://addons/godot_rl/editor/ui/output_box.gd")
const DialogFit := preload("res://addons/godot_rl/editor/ui/dialog_fit.gd")
const LaunchLabels := preload("res://addons/godot_rl/editor/launcher/launch_labels.gd")
const LaunchProblemText := preload("res://addons/godot_rl/editor/launcher/launch_problem_text.gd")

const TITLE := "Launch failed"
const FIX_PREFIX := "Fix: "
const OUTPUT_CAPTION := "Output of the game, last lines"
const COPY := "Copy Output"
const WIDTH_IN_LINES := 36.0

var lead := Label.new()
var details := Label.new()
var output_box := OutputBox.new()
var checkpoint := Label.new()
var copy_button: Button
var _content := VBoxContainer.new()
var _output_part := VBoxContainer.new()
var _output: RLProcessOutput


func _init() -> void:
	name = &"GodotRLLaunchProblem"
	title = TITLE
	ok_button_text = "Close"
	for label: Label in [lead, details, checkpoint]:
		label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	var caption := Label.new()
	caption.text = OUTPUT_CAPTION
	_output_part.add_child(caption)
	_output_part.add_child(output_box)
	for part: Control in [lead, details, _output_part, checkpoint]:
		_content.add_child(part)
	add_child(_content)
	copy_button = add_button(COPY)
	copy_button.pressed.connect(func() -> void: DisplayServer.clipboard_set(_output.text))


## Says `reason` and opens the dialog, with the `output` of the game (null: none).
func show_reason(reason: String, output: RLProcessOutput = null) -> void:
	title = TITLE
	lead.text = reason
	details.text = ""
	_open(output, "")


## Says what kept the scene of `report` (the report of a launch that could not run) from running, and opens the dialog;
## with `output` when it holds an error.
func show_report(report: RLSceneCheckReport, output: RLProcessOutput = null) -> void:
	title = "%s: %s" % [TITLE, LaunchLabels.scene_name(report.scene)] if not report.scene.is_empty() else TITLE
	_tell(report.diagnostics)
	var tells_more := output != null and RLProcessOutput.last_error(output.tail(OutputBox.MAX_LINES)) >= 0
	_open(output if tells_more else null, "")


## Says how the launch of `launcher` ended in a problem, with the `output` of its process (null: none), and opens the
## dialog.
func show_problem(launcher: RLLauncherStatus, output: RLProcessOutput) -> void:
	title = LaunchProblemText.title(launcher)
	_tell(launcher.problems)
	_open(output, LaunchProblemText.last_checkpoint(launcher))


## All the dialog says, without the output.
func message() -> String:
	return "\n".join([lead.text, details.text, checkpoint.text].filter(func(part: String) -> bool: return not part.is_empty()))


## The first problem leads; its fix and the other problems follow.
func _tell(problems: Array[RLDiagnostic]) -> void:
	lead.text = problems[0].message if not problems.is_empty() else ""
	var paragraphs := PackedStringArray()
	for problem in problems:
		var lines := PackedStringArray()
		if problem != problems[0]:
			lines.append(problem.message)
		var fix := CheckAdvice.for_diagnostic(problem)
		if not fix.is_empty():
			lines.append(FIX_PREFIX + fix)
		if not lines.is_empty():
			paragraphs.append("\n".join(lines))
	details.text = "\n\n".join(paragraphs)


func _open(output: RLProcessOutput, last_checkpoint: String) -> void:
	_output = output
	checkpoint.text = last_checkpoint
	details.visible = not details.text.is_empty()
	checkpoint.visible = not last_checkpoint.is_empty()
	_output_part.visible = output != null and not output.is_empty()
	copy_button.visible = _output_part.visible
	# A wrapping label tells its height for the width it has: without one, the dialog would open far too tall.
	var width := RLTheme.line_height(_content, WIDTH_IN_LINES)
	for part: Control in [lead, details, output_box, checkpoint]:
		part.custom_minimum_size.x = width
		part.size.x = width
		part.update_minimum_size()
	lead.add_theme_font_override(&"font", RLTheme.bold_font(lead))
	if _output_part.visible:
		output_box.show_output(output)
	if not visible:
		popup_centered()
	DialogFit.fit_later(self)
