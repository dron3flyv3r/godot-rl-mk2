@tool
extends ConfirmationDialog
## What a scene check found: a line for each thing that passed (a tick), then each warning and error with where it came
## from, how to fix it (RLCheckAdvice) and a button that shows the node it names in the editor, then what the check ran.
## Close ends it; the confirm button trains anyway (train_requested). Built again for each report, as tall as its lines
## need up to MAX_HEIGHT_IN_LINES, then it scrolls. Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const CheckAdvice := preload("res://addons/godot_rl/editor/launcher/check/check_advice.gd")
const DiagnosticOrigin := preload("res://addons/godot_rl/editor/launcher/check/diagnostic_origin.gd")
const SceneNodeLocator := preload("res://addons/godot_rl/editor/launcher/check/scene_node_locator.gd")
const LaunchLabels := preload("res://addons/godot_rl/editor/launcher/launch_labels.gd")

## The confirm button was pressed: train the scene although the check found problems.
signal train_requested()

const WIDTH_IN_LINES := 40.0
const MAX_HEIGHT_IN_LINES := 24.0
const SHOW_AGENT := "Show agent"
const SHOW_NODE := "Show node"

var context: RLEditorContext
var report: RLSceneCheckReport
var lines := VBoxContainer.new()
var _scroll := ScrollContainer.new()


func _init(context_: RLEditorContext) -> void:
	context = context_
	name = &"GodotRLCheckResult"
	cancel_button_text = "Close"
	_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	lines.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_scroll.add_child(lines)
	add_child(_scroll)
	confirmed.connect(train_requested.emit)
	lines.minimum_size_changed.connect(_fit_height)


## Shows `report_`'s findings and opens the dialog.
func show_report(report_: RLSceneCheckReport) -> void:
	report = report_
	title = "Check scene: %s" % LaunchLabels.scene_name(report.scene)
	ok_button_text = "Train anyway" if report.diagnostics.any(_is_problem) else "Train"
	_scroll.custom_minimum_size = Vector2(RLTheme.line_height(_scroll, WIDTH_IN_LINES), 0.0)
	for child in lines.get_children():
		lines.remove_child(child)
		child.queue_free()
	if report.agents > 0:
		_add_line(&"StatusSuccess", "%d agent%s · %d behavior%s" % [report.agents, _plural(report.agents), report.behaviors.size(), _plural(report.behaviors.size())])
	for diagnostic in report.diagnostics:
		if diagnostic.severity == RLDiagnostic.RLSeverity.INFO:
			_add_line(&"StatusSuccess", diagnostic.message)
	for severity in [RLDiagnostic.RLSeverity.ERROR, RLDiagnostic.RLSeverity.WARNING]:
		for diagnostic in report.diagnostics:
			if diagnostic.severity == severity:
				_add_problem(diagnostic)
	_add_line(&"NodeInfo", "%d test ticks ran with random actions (%d steps closed); no run folder was written." % [report.ticks, report.steps], true)
	popup_centered()


## The lines' room, up to the most the dialog grows to; the lines scroll beyond it. The dialog shrinks to match.
func _fit_height() -> void:
	var height := minf(lines.get_combined_minimum_size().y, RLTheme.line_height(_scroll, MAX_HEIGHT_IN_LINES))
	if _scroll.custom_minimum_size.y != height:
		_scroll.custom_minimum_size.y = height
		reset_size()
		if visible:
			popup_centered()


func _add_problem(diagnostic: RLDiagnostic) -> void:
	var icon_name := &"StatusError" if diagnostic.severity == RLDiagnostic.RLSeverity.ERROR else &"StatusWarning"
	var body := _add_line(icon_name, diagnostic.message)
	_add_note(body, "From: %s [%s]" % [DiagnosticOrigin.describe(diagnostic), diagnostic.code])
	var fix := CheckAdvice.for_diagnostic(diagnostic)
	if not fix.is_empty():
		_add_note(body, "Fix: %s" % fix)
	var node := SceneNodeLocator.find(context, diagnostic)
	if node != null:
		var show_button := Button.new()
		show_button.text = SHOW_AGENT if node.has_method(&"_rl_core") else SHOW_NODE
		show_button.flat = true
		show_button.size_flags_horizontal = Control.SIZE_SHRINK_BEGIN
		show_button.pressed.connect(SceneNodeLocator.reveal.bind(context, node))
		body.add_child(show_button)


## A line: its icon and its text; returns the box the text sits in, for notes under it.
func _add_line(icon_name: StringName, message: String, dim := false) -> VBoxContainer:
	var row := HBoxContainer.new()
	lines.add_child(row)
	var icon := TextureRect.new()
	icon.texture = RLTheme.icon(row, icon_name)
	icon.stretch_mode = TextureRect.STRETCH_KEEP_CENTERED
	icon.size_flags_vertical = Control.SIZE_SHRINK_BEGIN
	row.add_child(icon)
	var body := VBoxContainer.new()
	body.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	row.add_child(body)
	var label := Label.new()
	label.text = message
	label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	body.add_child(label)
	if dim:
		label.add_theme_color_override(&"font_color", RLTheme.dim_text(label))
	return body


func _add_note(body: VBoxContainer, note: String) -> void:
	var label := Label.new()
	label.text = note
	label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	body.add_child(label)
	label.add_theme_color_override(&"font_color", RLTheme.dim_text(label))


static func _is_problem(diagnostic: RLDiagnostic) -> bool:
	return diagnostic.severity != RLDiagnostic.RLSeverity.INFO


static func _plural(count: int) -> String:
	return "" if count == 1 else "s"
