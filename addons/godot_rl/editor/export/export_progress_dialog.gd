@tool
extends AcceptDialog
## An export while it runs and how it ended: the step it is at, then the game's folder, or Godot's output when it failed.
## The editor can be used meanwhile. Closing it while the export runs stops the export. Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const DialogFit := preload("res://addons/godot_rl/editor/ui/dialog_fit.gd")
const OutputBox := preload("res://addons/godot_rl/editor/ui/output_box.gd")
const RLFindingsList := preload("res://addons/godot_rl/editor/export/findings_list.gd")

const WIDTH_IN_LINES := 40.0
const WEB := "Web"
const NEEDS_SERVER := "A browser cannot open the file from disk. Put the folder on a web server or a host such as itch.io."
const STEPS := {
	RLExportJob.RLStep.COPY: "Copying the project…",
	RLExportJob.RLStep.EXPORT: "Godot is exporting…",
}

var lead := Label.new()
var detail := Label.new()
var findings: RLFindingsList
var output_box := OutputBox.new()
var show_folder: Button
var copy_output: Button

var _context: RLEditorContext
var _job: RLExportJob
var _warnings: Array[RLDiagnostic] = []
var _content := VBoxContainer.new()


## `report` is what the job found in the project; its warnings are shown again at the end.
func _init(context: RLEditorContext, job: RLExportJob, report: Array[RLDiagnostic]) -> void:
	_context = context
	_job = job
	_warnings = report.filter(func(entry: RLDiagnostic) -> bool: return entry.severity == RLDiagnostic.RLSeverity.WARNING)
	title = "Export without .NET"
	exclusive = false
	findings = RLFindingsList.new(context)
	for part: Control in [lead, detail, findings, output_box]:
		_content.add_child(part)
	for label: Label in [lead, detail]:
		label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	add_child(_content)
	show_folder = add_button("Show in Folder")
	show_folder.pressed.connect(func() -> void: _context.show_in_file_manager(_job.target()))
	copy_output = add_button("Copy Output")
	copy_output.pressed.connect(func() -> void: DisplayServer.clipboard_set(_job.output().text))
	job.step_changed.connect(_show_step)
	job.ended.connect(_show_end)


func open() -> void:
	_context.host_dialog(self)
	for part: Control in [lead, detail, output_box]:
		part.custom_minimum_size.x = RLTheme.line_height(_content, WIDTH_IN_LINES)
	lead.add_theme_font_override(&"font", RLTheme.bold_font(lead))
	lead.text = "Exporting %s…" % _job.preset.name
	ok_button_text = "Cancel"
	for part: CanvasItem in [findings, output_box, show_folder, copy_output]:
		part.visible = false
	_show_step()
	popup_centered()
	DialogFit.fit_later(self)


func _process(_delta: float) -> void:
	if _job.is_running():
		_job.poll()


func _exit_tree() -> void:
	if _job.is_running():
		_job.cancel()


func _show_step() -> void:
	if STEPS.has(_job.step):
		detail.text = STEPS[_job.step]


func _show_end(problems: Array[RLDiagnostic]) -> void:
	ok_button_text = "Close"
	if problems.is_empty():
		_show_success()
	else:
		_show_failure(problems)
	DialogFit.fit_later(self)


func _show_success() -> void:
	lead.text = "Exported %s to %s" % [_job.preset.name, _job.target()]
	detail.text = NEEDS_SERVER if _job.preset.platform == WEB else ""
	detail.visible = not detail.text.is_empty()
	show_folder.visible = true
	findings.visible = not _warnings.is_empty()
	if findings.visible:
		findings.show_report(_warnings, lead.custom_minimum_size.x)


func _show_failure(problems: Array[RLDiagnostic]) -> void:
	lead.text = "The export failed."
	detail.visible = false
	findings.visible = true
	findings.show_report(problems, lead.custom_minimum_size.x)
	var printed := _job.output()
	output_box.visible = not printed.is_empty()
	copy_output.visible = output_box.visible
	if output_box.visible:
		output_box.show_output(printed)
