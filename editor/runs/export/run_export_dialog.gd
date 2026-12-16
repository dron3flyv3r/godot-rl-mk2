@tool
extends ConfirmationDialog
## Export a run: which of its models, where to put it in the project, whether to set it on the behavior (every agent
## with that behavior then plays it) and whether to also save the whole run as a zip archive. The choices are read
## when the dialog is made from what the run kept (its models are discovered, not listed). Confirming does it and
## reports every problem as a diagnostic; `exported` carries them. Preloaded, no class_name.

const RunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const RunModel := preload("res://addons/godot_rl/editor/common/run_model.gd")
const RunText := preload("res://addons/godot_rl/editor/runs/run_text.gd")
const RunExporter := preload("res://addons/godot_rl/editor/runs/export/run_exporter.gd")
const BehaviorFiles := preload("res://addons/godot_rl/editor/runs/export/behavior_files.gd")
const SectionHeader := preload("res://addons/godot_rl/editor/ui/section_header.gd")
const ChartMath := preload("res://addons/godot_rl/editor/ui/chart/chart_math.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

## Confirmed and done; the problems it found (none when everything worked).
signal exported(problems: Array[RLDiagnostic])

const DEFAULT_FOLDER := "res://models"
const MODEL_EXTENSION := ".rlmodel"
const ARCHIVE_EXTENSION := ".zip"
## The dialog's content width in font sizes.
const WIDTH_EM := 46

var run: RunFolder
var context: RLEditorContext
var models: Array[RunModel] = []
var model_buttons: Array[CheckBox] = []
var destination := LineEdit.new()
var choose_destination := Button.new()
var use_for_behavior := CheckBox.new()
var behavior_files := PackedStringArray()
var save_archive := CheckBox.new()
var archive_path := LineEdit.new()
var choose_archive := Button.new()
var include_checkpoints := CheckBox.new()
var summary := Label.new()
var behavior_note := Label.new()
var archive_note := Label.new()

var _column := VBoxContainer.new()
var _model_group := ButtonGroup.new()
var _file_dialog: FileDialog


func _init(context_: RLEditorContext, run_: RunFolder, use_it := false, project_root := "res://") -> void:
	context = context_
	run = run_
	title = "Export run"
	wrap_controls = true
	ok_button_text = "Export"
	add_child(_column)
	var column := _column
	column.add_child(summary)
	column.add_child(SectionHeader.new("Which model"))
	models = run.models()
	for model in models:
		var button := CheckBox.new()
		button.button_group = _model_group
		button.text = model_text(model)
		model_buttons.append(button)
		column.add_child(button)
	if not model_buttons.is_empty():
		model_buttons[_default_model_index()].button_pressed = true
	column.add_child(SectionHeader.new("Add it to the project"))
	column.add_child(_path_row(destination, choose_destination, _default_destination()))
	choose_destination.pressed.connect(_choose_file.bind(destination, MODEL_EXTENSION, true))
	behavior_files = BehaviorFiles.named(run.behavior, project_root) if not run.behavior.is_empty() else PackedStringArray()
	use_for_behavior.text = "Use it for the behavior and switch it to Inference"
	use_for_behavior.disabled = behavior_files.is_empty()
	use_for_behavior.button_pressed = use_it and not behavior_files.is_empty()
	column.add_child(use_for_behavior)
	behavior_note.text = _behavior_text()
	behavior_note.tooltip_text = behavior_note.text
	behavior_note.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	column.add_child(behavior_note)
	column.add_child(SectionHeader.new("Also save the whole run"))
	save_archive.text = "Run archive (.zip)"
	save_archive.toggled.connect(_on_archive_toggled)
	column.add_child(save_archive)
	column.add_child(_path_row(archive_path, choose_archive, _default_archive()))
	choose_archive.pressed.connect(_choose_file.bind(archive_path, ARCHIVE_EXTENSION, false))
	include_checkpoints.text = "Include checkpoints"
	include_checkpoints.toggled.connect(func(_on: bool) -> void: _update_archive_note())
	column.add_child(include_checkpoints)
	column.add_child(archive_note)
	_on_archive_toggled(false)
	confirmed.connect(export)
	visibility_changed.connect(_free_when_closed)
	about_to_popup.connect(fit_to_theme)
	summary.text = _summary_text()


## The model chosen in the list, or null when the run kept none.
func chosen_model() -> RunModel:
	for i in model_buttons.size():
		if model_buttons[i].button_pressed:
			return models[i]
	return null


## "Best model", "Best of lesson 2 model": a kind of model and the lesson of the per-lesson kinds.
static func model_text(model: RunModel) -> String:
	var kind := String(RunModel.ModelKind.find_key(model.kind)).replace("_", " ").to_lower()
	var words := kind.substr(0, 1).to_upper() + kind.substr(1)
	if model.lesson != null:
		words += " %d" % (int(model.lesson) + 1)
	return "%s model  ·  %s%s" % [words, model.path.get_file(), _size_text(model.path)]


## Does what the dialog says; returns the problems (none when it worked) and emits `exported`.
func export() -> Array[RLDiagnostic]:
	var problems: Array[RLDiagnostic] = []
	var model := chosen_model()
	if model != null:
		var failure := RunExporter.copy_model(model.path, destination.text)
		if failure != null:
			problems.append(failure)
		else:
			_refresh_filesystem(destination.text)
			if use_for_behavior.button_pressed:
				problems.append_array(_use_it(destination.text))
	if save_archive.button_pressed:
		var failure := RunExporter.write_archive(run, archive_path.text, include_checkpoints.button_pressed)
		if failure != null:
			problems.append(failure)
	for problem in problems:
		RLLog.report(problem)
	exported.emit(problems)
	return problems


func _use_it(model_path: String) -> Array[RLDiagnostic]:
	var problems: Array[RLDiagnostic] = []
	var model := ResourceLoader.load(model_path, "", ResourceLoader.CACHE_MODE_REPLACE) if ResourceLoader.exists(model_path) else null
	if model == null:
		problems.append(RLDiagnostic.make(RLDiagnostic.Severity.WARNING, &"export.not_imported", model_path,
				"The model is copied, but the editor has not imported it yet; set it on the behavior in the Inspector."))
		return problems
	for file in behavior_files:
		if not BehaviorFiles.use_model(file, model):
			problems.append(RLDiagnostic.make(RLDiagnostic.Severity.ERROR, &"export.behavior_not_saved", file, "Could not save the behavior."))
	return problems


func _refresh_filesystem(path: String) -> void:
	if context.editor == null:
		return
	var filesystem: Object = context.editor.get_resource_filesystem()
	if filesystem.has_method(&"reimport_files"):
		filesystem.call(&"reimport_files", PackedStringArray([path]))
	else:
		filesystem.call(&"scan")


func _default_model_index() -> int:
	for i in models.size():
		if models[i].kind == RunModel.ModelKind.BEST:
			return i
	return 0


func _default_destination() -> String:
	return "%s/%s_%s%s" % [DEFAULT_FOLDER, run.behavior, run.run_name.validate_filename(), MODEL_EXTENSION]


func _default_archive() -> String:
	return OS.get_system_dir(OS.SYSTEM_DIR_DOCUMENTS).path_join("%s_%s%s" % [run.behavior, run.run_name.validate_filename(), ARCHIVE_EXTENSION])


func _summary_text() -> String:
	var progress: RLRunProgress = run.section(RLRunProgress)
	var started := RunText.local_time((run.section(RLRunDescription) as RLRunDescription).started)
	var parts: Array[String] = [run.behavior, run.run_name]
	if not started.is_empty():
		parts.append(started)
	if progress != null:
		parts.append("%s steps" % RunText.count(progress.steps))
	parts.append(String(RunFolder.RunStatus.find_key(run.status)).to_lower())
	return "  ·  ".join(parts)


func _behavior_text() -> String:
	if behavior_files.is_empty():
		return "No behavior resource named \"%s\" in the project: set the model on the behavior in the Inspector." % run.behavior
	var names := ", ".join(Array(behavior_files).map(func(path: String) -> String: return path.get_file()))
	return "Sets the model of %s. Every agent with this behavior then uses it." % names


func _on_archive_toggled(on: bool) -> void:
	archive_path.editable = on
	choose_archive.disabled = not on
	include_checkpoints.disabled = not on
	_update_archive_note()


func _update_archive_note() -> void:
	archive_note.text = "run.json, metrics and models: %s." % RunText.size(RunExporter.archive_size(run, include_checkpoints.button_pressed))


func _path_row(field: LineEdit, button: Button, text: String) -> HBoxContainer:
	var row := HBoxContainer.new()
	field.text = text
	field.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	row.add_child(field)
	button.icon = null
	button.text = "…"
	row.add_child(button)
	return row


func _choose_file(field: LineEdit, extension: String, inside_project: bool) -> void:
	if _file_dialog == null:
		_file_dialog = FileDialog.new()
		_file_dialog.file_mode = FileDialog.FILE_MODE_SAVE_FILE
		add_child(_file_dialog)
	_file_dialog.access = FileDialog.ACCESS_RESOURCES if inside_project else FileDialog.ACCESS_FILESYSTEM
	_file_dialog.filters = PackedStringArray(["*%s" % extension])
	_file_dialog.current_path = field.text
	for connection in _file_dialog.file_selected.get_connections():
		_file_dialog.file_selected.disconnect(connection["callable"])
	_file_dialog.file_selected.connect(func(path: String) -> void: field.text = path)
	_file_dialog.popup_centered_ratio()


static func _size_text(path: String) -> String:
	var file := FileAccess.open(path, FileAccess.READ)
	return "  ·  %s" % RunText.size(file.get_length()) if file != null else ""


func _free_when_closed() -> void:
	if not visible:
		queue_free()


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED and is_inside_tree():
		fit_to_theme()


## Sizes and colours from the editor's theme; asked once the dialog is under the editor's controls, before it shows.
func fit_to_theme() -> void:
	_column.custom_minimum_size.x = RLTheme.font_size(summary) * WIDTH_EM
	for label in [summary, behavior_note, archive_note]:
		label.add_theme_color_override(&"font_color", RLTheme.dim_text(summary))
	reset_size()
