@tool
extends RLPlanDialog
## Project > Tools > "GodotRL: Export without .NET…": pick one of the project's export presets, see what is different in the
## exported game, and start the export (an ExportPlan). Presets are set up in Godot's own Export window. Preloaded, no
## class_name.

const RLExportPlan := preload("res://addons/godot_rl/editor/export/export_plan.gd")
const StandardGodot := preload("res://addons/godot_rl/editor/export/standard_godot.gd")
const RLFindingsList := preload("res://addons/godot_rl/editor/export/findings_list.gd")
const SegmentedControl := preload("res://addons/godot_rl/editor/ui/segmented_control.gd")

const DIFFERENCES := "What is different in the exported game"
const NO_PATH := "The preset has no Export Path."
const NOT_FOUND := "Not found"
const WRONG_GODOT := {
	StandardGodot.RLFit.NOT_FOUND: "There is no program there.",
	StandardGodot.RLFit.NOT_GODOT: "That program is not Godot.",
	StandardGodot.RLFit.HAS_DOTNET: "That is the .NET Godot. Choose the standard one.",
	StandardGodot.RLFit.OTHER_VERSION: "That Godot has another version than this editor.",
}

## The preset picked last in this project, and the standard Godot of this computer.
static var picked_preset := RLUiStateKey.new(&"export/preset", "")
static var chosen_godot := RLUiStateKey.new(&"export/standard_godot", "")

var preset_button := OptionButton.new()
var edit_presets := Button.new()
var build := SegmentedControl.new()
var target_label := Label.new()
var godot_label := Label.new()
var choose_godot := Button.new()
var findings: RLFindingsList

var _presets: Array[RLExportPreset] = []
var _plan := RLExportPlan.new()
var _file_dialog := FileDialog.new()


func _init(context_: RLEditorContext = null) -> void:
	super(context_)
	title = "Export without .NET"
	ok_button_text = "Export"
	caption_width_in_lines = 7.0
	_plan.job = RLExportJob.new()
	edit_presets.text = "Edit Presets…"
	edit_presets.pressed.connect(_edit_presets)
	preset_button.item_selected.connect(_pick)
	add_row("Preset", _beside(preset_button, edit_presets))
	build.add_option("Release")
	build.add_option("Debug")
	var build_box := HBoxContainer.new()
	build_box.add_child(build)
	add_row("Build", build_box)
	_cut_short(target_label)
	add_row("Save as", target_label)
	choose_godot.text = "Choose…"
	choose_godot.pressed.connect(func() -> void: _file_dialog.popup_centered_ratio(0.5))
	_cut_short(godot_label)
	add_row("Standard Godot", _beside(godot_label, choose_godot))
	add_content(make_heading(DIFFERENCES))
	findings = RLFindingsList.new(context_)
	add_content(findings)
	finish_rows()
	_file_dialog.access = FileDialog.ACCESS_FILESYSTEM
	_file_dialog.file_mode = FileDialog.FILE_MODE_OPEN_FILE
	_file_dialog.use_native_dialog = true
	_file_dialog.file_selected.connect(use_godot)
	add_child(_file_dialog)


func plan() -> RLPlan:
	_plan.job.debug = build.selected() == 1
	return _plan


func open() -> void:
	edit_presets.visible = context.editor.has_export_window()
	_plan.job.project_root = context.project_root
	_plan.job.godot = StandardGodot.find(context.editor.computer_setting(chosen_godot))
	context.save_before_running()
	_presets = RLExportPreset.read_all(FileAccess.get_file_as_string(context.project_root.path_join(RLExportPreset.FILE.get_file())))
	super()
	_show_godot()
	var last: String = context.editor.project_state(picked_preset)
	for i in _presets.size():
		preset_button.add_item(_presets[i].name)
		if _presets[i].name == last:
			preset_button.select(i)
	_inspect()


## Exports with the program at `path` from now on, if it is the standard Godot of this version.
func use_godot(path: String) -> void:
	var fit := StandardGodot.check(path)
	note_label.text = WRONG_GODOT.get(fit, "")
	if fit == StandardGodot.RLFit.FITS:
		context.editor.set_computer_setting(chosen_godot, path)
		_plan.job.godot = path
	_show_godot()
	refresh()


func _pick(index: int) -> void:
	context.editor.set_project_state(picked_preset, _presets[index].name)
	_inspect()


func _inspect() -> void:
	var job := _plan.job
	job.preset = _presets[preset_button.selected] if preset_button.selected >= 0 else null
	_plan.report = []
	if job.preset != null:
		_plan.report = job.inspect()
		target_label.text = job.target() if not job.target().is_empty() else NO_PATH
		target_label.tooltip_text = target_label.text
		findings.show_report(_plan.report, RLTheme.line_height(findings, width_in_lines))
	refresh()


func _show_godot() -> void:
	godot_label.text = _plan.job.godot if not _plan.job.godot.is_empty() else NOT_FOUND
	godot_label.tooltip_text = godot_label.text


## Godot's window blocks the editor too, so this one makes room for it.
func _edit_presets() -> void:
	var editor := context.editor
	hide()
	editor.open_export_window.call_deferred()


static func _beside(main: Control, button: Button) -> HBoxContainer:
	var box := HBoxContainer.new()
	main.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	box.add_child(main)
	box.add_child(button)
	return box


static func _cut_short(label: Label) -> void:
	label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	label.mouse_filter = Control.MOUSE_FILTER_PASS
