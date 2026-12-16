@tool
class_name RLExportModelDialog
extends ConfirmationDialog
## The Export / Use model dialog. For a run: choose which of its models (best, the best of a lesson, the latest), where it
## goes in the project, whether a behavior should play it in Inference mode, and whether to also save the whole run as a
## zip archive. For a model already in the project only the behavior part. Confirming performs the dialog's ExportPlan.
## Open it with open_for_run() (the Runs page's Export / Use Model) or open_for_project_model() (the Models page).
## It is DIALOG_WIDTH_IN_LINES wide and at most MAX_HEIGHT_IN_LINES tall (its content scrolls past that), both in lines
## of the editor's text, so it fits the editor and its buttons stay in view.

const ExportPlan := preload("res://addons/godot_rl/editor/models/export_plan.gd")
const ModelListing := preload("res://addons/godot_rl/editor/models/model_listing.gd")
const NumberText := preload("res://addons/godot_rl/editor/models/number_text.gd")
const BehaviorFiles := preload("res://addons/godot_rl/editor/common/behavior_files.gd")
const ModelUser := preload("res://addons/godot_rl/editor/common/model_user.gd")
const ModelUsers := preload("res://addons/godot_rl/editor/common/model_users.gd")
const ModelFacts := preload("res://addons/godot_rl/editor/common/model_facts.gd")
const ProjectDependencies := preload("res://addons/godot_rl/editor/common/project_dependencies.gd")
const RunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const RunLibrary := preload("res://addons/godot_rl/editor/common/run_library.gd")
const RunModel := preload("res://addons/godot_rl/editor/common/run_model.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const SectionHeader := preload("res://addons/godot_rl/editor/ui/section_header.gd")
const ValueGrid := preload("res://addons/godot_rl/editor/ui/value_grid.gd")

const DEFAULT_PROJECT_ROOT := "res://"
const DEFAULT_MODELS_FOLDER := "res://models"
const DIALOG_WIDTH_IN_LINES := 44.0
const MAX_HEIGHT_IN_LINES := 30.0
const MAX_LISTED_AGENTS := 4
const OVERWRITES := "A file is already there and will be replaced."

## The plan was performed with no problem.
signal exported(plan: ExportPlan)

var context: RLEditorContext
## The run whose model is exported; null to use a model of the project.
var run: RunFolder
## The model of the project to use (without a run).
var project_model := ""
var project_root := DEFAULT_PROJECT_ROOT

var best_option := CheckBox.new()
var lesson_option := CheckBox.new()
var latest_option := CheckBox.new()
var lesson_picker := OptionButton.new()
var target_edit := LineEdit.new()
var target_button := Button.new()
var overwrite_label := Label.new()
var use_behavior := CheckBox.new()
var behavior_picker := OptionButton.new()
var users_label := Label.new()
var after_grid := ValueGrid.new()
var archive_check := CheckBox.new()
var archive_edit := LineEdit.new()
var archive_button := Button.new()
var checkpoints_check := CheckBox.new()
var archive_size_label := Label.new()
var problem_label := Label.new()
var summary_label := Label.new()
## Under each "Which model" option, what that model is.
var best_explanation := Label.new()
var lesson_explanation := Label.new()
var latest_explanation := Label.new()

var _dependencies: ProjectDependencies
var _models: Array[RunModel] = []
var _models_folder := DEFAULT_MODELS_FOLDER
var _behavior_paths := PackedStringArray()
var _behavior_hint := ""
var _target_edited := false
var _run_sections: Array[Control] = []
var _afterwards: Array[Control] = []
var _target_dialog := FileDialog.new()
var _archive_dialog := FileDialog.new()
var _content := VBoxContainer.new()
var _scroll := ScrollContainer.new()
## Labels that wrap at the content's width.
var _wrapping: Array[Label] = []
var _dim_labels: Array[Label] = []


## The dialog for a run's models; `initial` is the model to preselect (null: the best, else the latest).
static func open_for_run(context_: RLEditorContext, run_: RunFolder, initial: RunModel = null, root := DEFAULT_PROJECT_ROOT) -> RLExportModelDialog:
	var dialog := RLExportModelDialog.new(context_)
	dialog.project_root = root
	dialog.run = run_
	dialog._behavior_hint = run_.behavior
	dialog._popup(initial)
	return dialog


## The dialog to make a behavior use a model that is in the project already.
static func open_for_project_model(context_: RLEditorContext, model_path: String, behavior_hint := "", root := DEFAULT_PROJECT_ROOT) -> RLExportModelDialog:
	var dialog := RLExportModelDialog.new(context_)
	dialog.project_root = root
	dialog.project_model = model_path
	dialog._behavior_hint = behavior_hint
	dialog._popup(null)
	return dialog


## Ticks "use it for a behavior" when the project has a behavior file to use it for.
func use_for_behavior() -> void:
	if not use_behavior.disabled:
		use_behavior.button_pressed = true
		_refresh()


func _init(context_: RLEditorContext = null) -> void:
	context = context_
	exclusive = true
	dialog_hide_on_ok = false
	ok_button_text = "Export"
	_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_content.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_scroll.add_child(_content)
	add_child(_scroll)
	_build_summary()
	_build_model_choice()
	_build_target()
	_build_behavior()
	_build_afterwards()
	_build_archive()
	_wrap(problem_label)
	_content.add_child(problem_label)
	for dialog in [_target_dialog, _archive_dialog]:
		add_child(dialog)
	confirmed.connect(_export)
	canceled.connect(queue_free)


## The plan the dialog's choices make.
func plan() -> ExportPlan:
	var made := ExportPlan.new()
	made.run = run
	made.model_path = chosen_model_path()
	made.target_path = target_edit.text if run != null else project_model
	if use_behavior.button_pressed and behavior_picker.selected >= 0:
		made.behavior_path = _behavior_paths[behavior_picker.selected]
	if archive_check.button_pressed and run != null:
		made.archive_path = archive_edit.text
		made.include_checkpoints = checkpoints_check.button_pressed
	return made


## The model file the choices pick: the run's best, a lesson's or the latest model; the project model without a run.
func chosen_model_path() -> String:
	var model := chosen_run_model()
	return model.path if model != null else project_model


func chosen_run_model() -> RunModel:
	if run == null:
		return null
	if lesson_option.button_pressed:
		return lesson_picker.get_item_metadata(lesson_picker.selected) if lesson_picker.selected >= 0 else null
	return _model_of_kind(RunModel.ModelKind.LATEST if latest_option.button_pressed else RunModel.ModelKind.BEST)


func _popup(initial: RunModel) -> void:
	context.dialog_parent().add_child(self)
	_dependencies = ProjectDependencies.scan(project_root)
	_models_folder = _folder_of_project_models()
	if run != null:
		_models = run.models()
	title = "Export run" if run != null else "Use model"
	ok_button_text = "Export" if run != null else "Use"
	for section in _run_sections:
		section.visible = run != null
	_fill_run(initial)
	_fill_behaviors()
	_style()
	_refresh()
	popup_centered(Vector2i(_fit(), 0))


func _fill_run(initial: RunModel) -> void:
	if run == null:
		summary_label.text = project_model.get_file()
		return
	summary_label.text = _run_summary()
	var progress: RLRunProgress = run.section(RLRunProgress)
	_describe_option(best_option, best_explanation, "Best model", "reward %s" % NumberText.reward(progress.best_reward),
			"Saved at %s steps (highest mean reward over recent episodes)" % NumberText.grouped(int(progress.best_step if progress.best_step != null else 0)),
			_model_of_kind(RunModel.ModelKind.BEST) != null)
	_describe_option(latest_option, latest_explanation, "Latest model", "reward %s" % NumberText.reward(progress.reward),
			("So far, " if run.is_running() else "End of training, ") + "%s steps" % NumberText.grouped(progress.steps),
			_model_of_kind(RunModel.ModelKind.LATEST) != null)
	var lesson_models := _lesson_models()
	for model in lesson_models:
		lesson_picker.add_item(_lesson_label(model))
		lesson_picker.set_item_metadata(lesson_picker.item_count - 1, model)
	_describe_option(lesson_option, lesson_explanation, "Best of a lesson", "", "The best model while each curriculum lesson was active", not lesson_models.is_empty())
	var start := initial if initial != null else (_model_of_kind(RunModel.ModelKind.BEST) if _model_of_kind(RunModel.ModelKind.BEST) != null else _model_of_kind(RunModel.ModelKind.LATEST))
	_select_option(start)
	var size_files := ExportPlan.archive_files(run, false)
	archive_size_label.text = "run.json, config, metrics, models · %s" % ModelFacts.size_label(ExportPlan.total_size(run, size_files))
	var checkpoints := run.checkpoints()
	checkpoints_check.visible = not checkpoints.is_empty()
	checkpoints_check.text = "Include the %d checkpoints (%s)" % [checkpoints.size(), ModelFacts.size_label(ExportPlan.total_size(run, _checkpoint_files()))]
	archive_edit.text = OS.get_system_dir(OS.SYSTEM_DIR_DOCUMENTS).path_join("%s_%s.zip" % [_file_safe(run.run_name), Time.get_date_string_from_system()])


func _select_option(model: RunModel) -> void:
	if model == null:
		return
	match model.kind:
		RunModel.ModelKind.LATEST:
			latest_option.button_pressed = true
		RunModel.ModelKind.BEST:
			best_option.button_pressed = true
		_:
			lesson_option.button_pressed = true
			for i in lesson_picker.item_count:
				if lesson_picker.get_item_metadata(i).path == model.path:
					lesson_picker.select(i)


func _fill_behaviors() -> void:
	_behavior_paths = BehaviorFiles.find(project_root)
	var playing := _behaviors_playing_the_model()
	var preferred := -1
	for i in _behavior_paths.size():
		var behavior := ResourceLoader.load(_behavior_paths[i]) as RLBehavior
		behavior_picker.add_item(_behavior_paths[i].get_file())
		behavior_picker.set_item_tooltip(i, _behavior_paths[i])
		var is_hinted := behavior != null and not _behavior_hint.is_empty() and behavior.get_display_name() == _behavior_hint
		if preferred < 0 and (is_hinted or playing.has(_behavior_paths[i])):
			preferred = i
	use_behavior.disabled = _behavior_paths.is_empty()
	if preferred >= 0:
		behavior_picker.select(preferred)
	use_behavior.button_pressed = preferred >= 0 or run == null and not _behavior_paths.is_empty()


## The behavior files that hold the model of the project this dialog is about.
func _behaviors_playing_the_model() -> PackedStringArray:
	var playing := PackedStringArray()
	if run == null:
		for user in ModelUsers.of(project_model, _dependencies):
			if user.kind == ModelUser.Kind.BEHAVIOR_FILE:
				playing.append(user.path)
	return playing


func _refresh() -> void:
	_update_default_target()
	overwrite_label.visible = run != null and FileAccess.file_exists(target_edit.text)
	lesson_picker.disabled = not lesson_option.button_pressed
	behavior_picker.disabled = not use_behavior.button_pressed
	archive_edit.editable = archive_check.button_pressed
	archive_button.disabled = not archive_check.button_pressed
	checkpoints_check.disabled = not archive_check.button_pressed
	_update_afterwards()
	var made := plan()
	var problem := made.problem()
	if run == null and not use_behavior.button_pressed:
		problem = "Choose a behavior to use the model for."
	problem_label.text = problem
	get_ok_button().disabled = not problem.is_empty()
	if visible:
		_fit()
		reset_size()


func _update_default_target() -> void:
	if run == null or _target_edited:
		return
	var model := chosen_run_model()
	if model != null:
		target_edit.text = _models_folder.path_join(_default_file_name(model))


func _update_afterwards() -> void:
	var behavior_path := plan().behavior_path
	for control in _afterwards:
		control.visible = not behavior_path.is_empty()
	if behavior_path.is_empty():
		users_label.text = ""
		return
	var behavior := ResourceLoader.load(behavior_path) as RLBehavior
	after_grid.set_value("Behavior Name", behavior.get_display_name() if behavior != null else behavior_path.get_file())
	after_grid.set_value("Mode", RLBehavior.BehaviorMode.keys()[RLBehavior.BehaviorMode.INFERENCE].capitalize())
	after_grid.set_value("Model", plan().target_path.get_file())
	var agents := ModelUsers.agents_holding(behavior_path, _dependencies)
	users_label.text = "Every agent with this behavior uses it: %s." % _agents_text(agents) if not agents.is_empty() else "No scene holds this behavior yet."


func _export() -> void:
	var made := plan()
	var problems := made.perform(context)
	if problems.is_empty():
		exported.emit(made)
		hide()
		queue_free()
		return
	problem_label.text = "\n".join(problems.map(func(p: RLDiagnostic) -> String: return p.format()))
	_fit()
	reset_size()


func _build_summary() -> void:
	_wrap(summary_label)
	_content.add_child(summary_label)


func _build_model_choice() -> void:
	var header := SectionHeader.new("Which model")
	_content.add_child(header)
	_run_sections.append(header)
	var group := ButtonGroup.new()
	for option in [best_option, lesson_option, latest_option]:
		option.button_group = group
		option.toggled.connect(func(_on: bool) -> void: _refresh())
	lesson_picker.item_selected.connect(func(_i: int) -> void: _refresh())
	var lesson_row := HBoxContainer.new()
	lesson_row.add_child(lesson_option)
	lesson_row.add_child(lesson_picker)
	for control in [best_option, best_explanation, lesson_row, lesson_explanation, latest_option, latest_explanation]:
		_content.add_child(control)
		_run_sections.append(control)
	for explanation in [best_explanation, lesson_explanation, latest_explanation]:
		_wrap(explanation)
		_dim_labels.append(explanation)


func _build_target() -> void:
	var header := SectionHeader.new("Add it to the project")
	_content.add_child(header)
	_run_sections.append(header)
	var row := HBoxContainer.new()
	target_edit.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	target_edit.text_changed.connect(func(_text: String) -> void:
		_target_edited = true
		_refresh())
	row.add_child(target_edit)
	target_button.tooltip_text = "Choose file"
	target_button.pressed.connect(_target_dialog.popup_centered_ratio.bind(0.5))
	row.add_child(target_button)
	_content.add_child(row)
	overwrite_label.text = OVERWRITES
	_content.add_child(overwrite_label)
	_run_sections.append_array([row, overwrite_label])
	_target_dialog.file_mode = FileDialog.FILE_MODE_SAVE_FILE
	_target_dialog.access = FileDialog.ACCESS_RESOURCES
	_target_dialog.filters = PackedStringArray(["*.rlmodel ; GodotRL models"])
	_target_dialog.file_selected.connect(func(path: String) -> void:
		target_edit.text = path
		_target_edited = true
		_refresh())


func _build_behavior() -> void:
	var row := HBoxContainer.new()
	use_behavior.text = "Use it for behavior"
	use_behavior.toggled.connect(func(_on: bool) -> void: _refresh())
	behavior_picker.item_selected.connect(func(_i: int) -> void: _refresh())
	row.add_child(use_behavior)
	row.add_child(behavior_picker)
	var switch_label := Label.new()
	switch_label.text = "and switch it to Inference"
	row.add_child(switch_label)
	_content.add_child(row)
	_wrap(users_label)
	_content.add_child(users_label)
	_afterwards.append(users_label)


func _build_afterwards() -> void:
	var header := SectionHeader.new("Afterwards, in the Inspector")
	_content.add_child(header)
	_content.add_child(after_grid)
	_afterwards.append_array([header, after_grid])


func _build_archive() -> void:
	var header := SectionHeader.new("Also save the whole run")
	header.hint = "to share it or open it in another project"
	_content.add_child(header)
	archive_check.text = "Run archive (.zip)"
	archive_check.toggled.connect(func(_on: bool) -> void: _refresh())
	_content.add_child(archive_check)
	_content.add_child(archive_size_label)
	checkpoints_check.toggled.connect(func(_on: bool) -> void: _refresh())
	_content.add_child(checkpoints_check)
	var row := HBoxContainer.new()
	archive_edit.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	archive_edit.text_changed.connect(func(_text: String) -> void: _refresh())
	row.add_child(archive_edit)
	archive_button.tooltip_text = "Choose archive file"
	archive_button.pressed.connect(_archive_dialog.popup_centered_ratio.bind(0.5))
	row.add_child(archive_button)
	_content.add_child(row)
	_run_sections.append_array([header, archive_check, archive_size_label, checkpoints_check, row])
	_archive_dialog.file_mode = FileDialog.FILE_MODE_SAVE_FILE
	_archive_dialog.access = FileDialog.ACCESS_FILESYSTEM
	_archive_dialog.filters = PackedStringArray(["*.zip ; Run archive"])
	_archive_dialog.file_selected.connect(func(path: String) -> void:
		archive_edit.text = path
		_refresh())


func _describe_option(option: CheckBox, explanation_label: Label, text: String, detail: String, explanation: String,
		available: bool) -> void:
	option.text = "%s   %s" % [text, detail] if not detail.is_empty() else text
	option.tooltip_text = explanation
	option.disabled = not available
	explanation_label.text = explanation


func _run_summary() -> String:
	var progress: RLRunProgress = run.section(RLRunProgress)
	var description: RLRunDescription = run.section(RLRunDescription)
	var parts := PackedStringArray([run.behavior, run.run_name])
	if not description.started.is_empty():
		parts.append(description.started.left(16).replace("T", " "))
	parts.append("%s steps" % NumberText.grouped(progress.steps))
	parts.append(RunFolder.RunStatus.keys()[run.status].to_lower())
	return " · ".join(parts)


func _model_of_kind(kind: RunModel.ModelKind) -> RunModel:
	for model in _models:
		if model.kind == kind:
			return model
	return null


func _lesson_models() -> Array[RunModel]:
	var found: Array[RunModel] = []
	for model in _models:
		if model.kind == RunModel.ModelKind.BEST_OF_LESSON or model.kind == RunModel.ModelKind.LESSON_COMPLETE:
			found.append(model)
	return found


func _lesson_label(model: RunModel) -> String:
	var number := int(model.lesson) + 1
	return "Best of lesson %d" % number if model.kind == RunModel.ModelKind.BEST_OF_LESSON else "Lesson %d complete" % number


func _default_file_name(model: RunModel) -> String:
	var base := _file_safe(run.run_name)
	var suffix := ""
	match model.kind:
		RunModel.ModelKind.LATEST:
			suffix = "_latest"
		RunModel.ModelKind.BEST_OF_LESSON:
			suffix = "_lesson_%d" % (int(model.lesson) + 1)
		RunModel.ModelKind.LESSON_COMPLETE:
			suffix = "_lesson_%d_complete" % (int(model.lesson) + 1)
	return base + suffix + RunFolder.MODEL_EXTENSION


func _folder_of_project_models() -> String:
	var listing: ModelListing = ModelListing.read(project_root, RunLibrary.new(""), _dependencies)
	var models := listing.project
	return models[0].path.get_base_dir() if not models.is_empty() else DEFAULT_MODELS_FOLDER


func _checkpoint_files() -> PackedStringArray:
	var all := ExportPlan.archive_files(run, true)
	var checkpoint_files := PackedStringArray()
	for file in all:
		if file.begins_with(RunFolder.CHECKPOINTS + "/"):
			checkpoint_files.append(file)
	return checkpoint_files


func _agents_text(agents: PackedStringArray) -> String:
	var shown := agents.slice(0, MAX_LISTED_AGENTS)
	if agents.size() > MAX_LISTED_AGENTS:
		shown.append("and %d more" % (agents.size() - MAX_LISTED_AGENTS))
	return ", ".join(shown)


func _file_safe(text: String) -> String:
	return text.validate_filename() if not text.is_empty() else "model"


func _wrap(label: Label) -> void:
	label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_wrapping.append(label)


## Sizes the content for the editor's text: its width, each wrapping label shaped at that width (a label wraps at the
## width it has, so it is given it before the dialog measures it), and a height up to MAX_HEIGHT_IN_LINES, past which
## it scrolls. Returns the width.
func _fit() -> float:
	var width := RLTheme.line_height(_content, DIALOG_WIDTH_IN_LINES)
	_content.custom_minimum_size.x = width
	for label in _wrapping:
		if label.size.x != width:
			label.size.x = width
	var height := minf(_content.get_combined_minimum_size().y, RLTheme.line_height(_content, MAX_HEIGHT_IN_LINES))
	_scroll.custom_minimum_size = Vector2(width, height)
	return width


func _style() -> void:
	for button in [target_button, archive_button]:
		button.icon = RLTheme.icon(button, &"Folder")
	for label in _dim_labels:
		label.add_theme_color_override(&"font_color", RLTheme.dim_text(label))


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED and target_button.is_inside_tree():
		_style()
