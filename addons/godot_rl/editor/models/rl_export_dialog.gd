@tool
class_name RLExportDialog
extends RLPlanDialog
## The Export dialog: save a run's model as a file, or the whole run as a zip archive, outside the project. It never
## writes under res:// and never changes a behavior; to play a model in the project there is the Use Model dialog.
## Confirming performs the dialog's ExportPlan. Open it with open_for_run().

const RLExportPlan := preload("res://addons/godot_rl/editor/models/export_plan.gd")
const RLModelFacts := preload("res://addons/godot_rl/editor/common/model_facts.gd")
const RLRunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const RLRunModel := preload("res://addons/godot_rl/editor/common/run_model.gd")
const RunModelPicker := preload("res://addons/godot_rl/editor/models/run_model_picker.gd")
const RLSegmentedControl := preload("res://addons/godot_rl/editor/ui/segmented_control.gd")

const SAVE_LABELS := {RLExportPlan.Save.MODEL_FILE: "Model file", RLExportPlan.Save.WHOLE_RUN: "Whole run"}
const SAVES_OUTSIDE := "Saves outside the project. To play the model in this project, use Use Model."

var run: RLRunFolder

var save_control := RLSegmentedControl.new()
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
static func open_for_run(context_: RLEditorContext, run_: RLRunFolder, initial: RLRunModel = null) -> RLExportDialog:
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
	for save_kind: RLExportPlan.Save in SAVE_LABELS:
		save_control.add_option(SAVE_LABELS[save_kind], null, save_kind)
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
	note_label.text = SAVES_OUTSIDE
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
func plan() -> RLPlan:
	var made := RLExportPlan.new()
	made.run = run
	made.save = save()
	made.target_path = target_edit.text
	made.include_checkpoints = checkpoints_check.button_pressed
	var model := model_picker.selected_model()
	made.model_path = model.path if model != null else ""
	return made


func save() -> RLExportPlan.Save:
	return save_control.selected_id() as RLExportPlan.Save


func _fill_run() -> void:
	size_label.text = "run.json, config, metrics, models · %s" % RLModelFacts.size_label(RLExportPlan.total_size(run, RLExportPlan.archive_files(run, false)))
	var checkpoints := run.checkpoints()
	checkpoints_check.visible = not checkpoints.is_empty()
	var checkpoint_files := RLExportPlan.archive_files(run, true)
	checkpoint_files = PackedStringArray(Array(checkpoint_files).filter(func(file: String) -> bool: return file.begins_with(RLRunFolder.CHECKPOINTS + "/")))
	checkpoints_check.text = "Include the %d checkpoints (%s)" % [checkpoints.size(), RLModelFacts.size_label(RLExportPlan.total_size(run, checkpoint_files))]


func _changed() -> void:
	var whole_run := save() == RLExportPlan.Save.WHOLE_RUN
	_model_row.visible = not whole_run
	for row in _run_rows:
		row.visible = whole_run
	_file_dialog.filters = PackedStringArray(["*.zip ; Run archive"] if whole_run else ["*.rlmodel ; GodotRL models"])
	if not _target_edited:
		target_edit.text = _default_target()
	note_label.text = SAVES_OUTSIDE + ("\n" + OVERWRITES if _would_replace(target_edit.text) else "")
	refresh()


## Whether `path` is a file the export would write over.
func _would_replace(path: String) -> bool:
	return path.is_absolute_path() and FileAccess.file_exists(path)


## Where the file goes unless the user types a place: the default export folder, named after the run and the model.
func _default_target() -> String:
	var documents := RLExportPlan.default_folder()
	var file_name := run.run_name.validate_filename() if not run.run_name.is_empty() else "run"
	if save() == RLExportPlan.Save.WHOLE_RUN:
		return documents.path_join("%s_%s%s" % [file_name, Time.get_date_string_from_system(), RLExportPlan.ARCHIVE_EXTENSION])
	var model := model_picker.selected_model()
	return documents.path_join(file_name + (model.kind.export_suffix(model) if model != null else "") + RLRunFolder.MODEL_EXTENSION)
