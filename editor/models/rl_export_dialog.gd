@tool
class_name RLExportDialog
extends RLPlanDialog
## The Export dialog: save a run's model as a file, or the whole run as a zip archive, outside the project. It never
## writes under res:// and never changes a behavior; to play a model in the project there is the Use Model dialog.
## Confirming performs the dialog's ExportPlan. Open it with open_for_run().

const ExportPlan := preload("res://addons/godot_rl/editor/models/export_plan.gd")
const ModelFacts := preload("res://addons/godot_rl/editor/common/model_facts.gd")
const RunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const RunModel := preload("res://addons/godot_rl/editor/common/run_model.gd")
const RunModelPicker := preload("res://addons/godot_rl/editor/models/run_model_picker.gd")
const SegmentedControl := preload("res://addons/godot_rl/editor/ui/segmented_control.gd")

var run: RunFolder

var save_control := SegmentedControl.new()
var model_picker := RunModelPicker.new()
var target_edit := LineEdit.new()
var target_button := Button.new()
var checkpoints_check := CheckBox.new()
var size_label := Label.new()

var _model_row: Control
var _run_rows: Array[Control] = []
var _target_edited := false
var _file_dialog := FileDialog.new()


## The dialog for a run; `initial` is the model to preselect (null: the best, else the first).
static func open_for_run(context_: RLEditorContext, run_: RunFolder, initial: RunModel = null) -> RLExportDialog:
	var dialog := RLExportDialog.new(context_)
	dialog.run = run_
	dialog.model_picker.show_run(run_, initial)
	dialog._fill_run()
	dialog._changed()
	dialog.open()
	return dialog


func _init(context_: RLEditorContext = null) -> void:
	super(context_)
	title = "Export"
	ok_button_text = "Export"
	save_control.add_option("Model file")
	save_control.add_option("Whole run")
	save_control.selected_changed.connect(func(_index: int) -> void:
		_target_edited = false
		_changed())
	model_picker.item_selected.connect(func(_i: int) -> void: _changed())
	var target_box := HBoxContainer.new()
	target_edit.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	target_edit.text_changed.connect(func(_text: String) -> void:
		_target_edited = true
		_changed())
	target_button.tooltip_text = "Pick a file"
	target_button.pressed.connect(func() -> void: _file_dialog.popup_centered_ratio(0.5))
	target_box.add_child(target_edit)
	target_box.add_child(target_button)
	checkpoints_check.toggled.connect(func(_on: bool) -> void: _changed())
	var run_box := VBoxContainer.new()
	run_box.add_child(size_label)
	run_box.add_child(checkpoints_check)
	add_row("Save", save_control)
	_model_row = add_row("Model", model_picker)
	add_row("Save to", target_box)
	_run_rows.append(add_row("Contents", run_box))
	note_label.text = "Saves outside the project. To play the model in this project, use Use Model."
	finish_rows()
	_file_dialog.access = FileDialog.ACCESS_FILESYSTEM
	_file_dialog.file_mode = FileDialog.FILE_MODE_SAVE_FILE
	_file_dialog.file_selected.connect(func(path: String) -> void:
		target_edit.text = path
		_target_edited = true
		_changed())
	add_child(_file_dialog)
	target_button.icon = RLTheme.icon(target_button, &"Folder")


## The plan the dialog's choices make.
func plan() -> RefCounted:
	var made := ExportPlan.new()
	made.run = run
	made.save = save()
	made.target_path = target_edit.text
	made.include_checkpoints = checkpoints_check.button_pressed
	var model := model_picker.selected_model()
	made.model_path = model.path if model != null else ""
	return made


func save() -> ExportPlan.Save:
	return ExportPlan.Save.WHOLE_RUN if save_control.selected() == 1 else ExportPlan.Save.MODEL_FILE


func _fill_run() -> void:
	size_label.text = "run.json, config, metrics, models · %s" % ModelFacts.size_label(ExportPlan.total_size(run, ExportPlan.archive_files(run, false)))
	var checkpoints := run.checkpoints()
	checkpoints_check.visible = not checkpoints.is_empty()
	var checkpoint_files := ExportPlan.archive_files(run, true)
	checkpoint_files = PackedStringArray(Array(checkpoint_files).filter(func(file: String) -> bool: return file.begins_with(RunFolder.CHECKPOINTS + "/")))
	checkpoints_check.text = "Include the %d checkpoints (%s)" % [checkpoints.size(), ModelFacts.size_label(ExportPlan.total_size(run, checkpoint_files))]


func _changed() -> void:
	var whole_run := save() == ExportPlan.Save.WHOLE_RUN
	_model_row.visible = not whole_run
	for row in _run_rows:
		row.visible = whole_run
	_file_dialog.filters = PackedStringArray(["*.zip ; Run archive"] if whole_run else ["*.rlmodel ; GodotRL models"])
	if not _target_edited:
		target_edit.text = _default_target()
	refresh()


## Where the file goes unless the user types a place: the Documents folder, named after the run and the model.
func _default_target() -> String:
	var documents := OS.get_system_dir(OS.SYSTEM_DIR_DOCUMENTS)
	var name := run.run_name.validate_filename() if not run.run_name.is_empty() else "run"
	if save() == ExportPlan.Save.WHOLE_RUN:
		return documents.path_join("%s_%s%s" % [name, Time.get_date_string_from_system(), ExportPlan.ARCHIVE_EXTENSION])
	var model := model_picker.selected_model()
	return documents.path_join(name + (model.kind.export_suffix(model) if model != null else "") + RunFolder.MODEL_EXTENSION)
