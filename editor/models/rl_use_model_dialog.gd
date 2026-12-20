@tool
class_name RLUseModelDialog
extends RLPlanDialog
## The Use Model dialog: put a model in the project and set it on a behavior. The model is one of a run's (best, latest,
## a lesson's, ...) or a model the project has; the behavior is one of the project's behavior files. A run's model is
## copied next to the behavior's models (the path is shown); the behavior then plays the model in Inference mode, as one
## undo step. Confirming performs the dialog's UseModelPlan.
## Open it with open_for_run() (Use Model on the Runs page, Use... on a model row) or open_for_project_model() (the
## Models page).

const UseModelPlan := preload("res://addons/godot_rl/editor/models/use_model_plan.gd")
const BehaviorFiles := preload("res://addons/godot_rl/editor/common/behavior_files.gd")
const ModelUser := preload("res://addons/godot_rl/editor/common/model_user.gd")
const ModelUsers := preload("res://addons/godot_rl/editor/common/model_users.gd")
const ProjectDependencies := preload("res://addons/godot_rl/editor/common/project_dependencies.gd")
const RunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const RunModel := preload("res://addons/godot_rl/editor/common/run_model.gd")
const RunModelPicker := preload("res://addons/godot_rl/editor/models/run_model_picker.gd")

const OVERWRITES := "A file is already there and will be replaced."

## The run whose model is used; null to use a model of the project.
var run: RunFolder
## The model of the project to use (without a run).
var project_model := ""
var project_root := "res://"

var model_picker := RunModelPicker.new()
var model_label := Label.new()
var behavior_picker := OptionButton.new()
var target_label := Label.new()

var _behavior_paths := PackedStringArray()
var _behavior_hint := ""
var _picker_row: Control
var _label_row: Control
## Its caption reads "Copied to" for a run's model, "Used from" for one the project has.
var _target_caption: Label


## The dialog for a run's models; `initial` is the model to preselect (null: the best, else the first).
static func open_for_run(context_: RLEditorContext, run_: RunFolder, initial: RunModel = null, root := "res://") -> RLUseModelDialog:
	var dialog := RLUseModelDialog.new(context_)
	dialog.project_root = root
	dialog.run = run_
	dialog._behavior_hint = run_.behavior
	dialog.model_picker.show_run(run_, initial)
	dialog._open()
	return dialog


## The dialog to make a behavior use a model that is in the project already.
static func open_for_project_model(context_: RLEditorContext, model_path: String, behavior_hint := "", root := "res://") -> RLUseModelDialog:
	var dialog := RLUseModelDialog.new(context_)
	dialog.project_root = root
	dialog.project_model = model_path
	dialog._behavior_hint = behavior_hint
	dialog.model_label.text = model_path.get_file()
	dialog._open()
	return dialog


func _init(context_: RLEditorContext = null) -> void:
	super(context_)
	title = "Use Model"
	ok_button_text = "Use Model"
	model_picker.item_selected.connect(func(_i: int) -> void: _changed())
	behavior_picker.item_selected.connect(func(_i: int) -> void: _changed())
	target_label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	_picker_row = add_row("Model", model_picker)
	_label_row = add_row("Model", model_label)
	add_row("Behavior", behavior_picker)
	_target_caption = add_row("", target_label).get_child(0)
	finish_rows()


## The plan the dialog's choices make.
func plan() -> RefCounted:
	var made := UseModelPlan.new()
	if _behavior_index() >= 0:
		made.behavior_path = _behavior_paths[_behavior_index()]
	var model := chosen_run_model()
	made.model_path = model.path if model != null else project_model
	made.target_path = _target_path(made.behavior_path, model)
	return made


## The run's model the picker has chosen; null for a model of the project.
func chosen_run_model() -> RunModel:
	return model_picker.selected_model() if run != null else null


func _open() -> void:
	_picker_row.visible = run != null
	_label_row.visible = run == null
	_fill_behaviors()
	_changed()
	open()


func _fill_behaviors() -> void:
	_behavior_paths = BehaviorFiles.find(project_root)
	var playing := _behaviors_playing_the_model()
	var preferred := -1
	for i in _behavior_paths.size():
		var behavior := ResourceLoader.load(_behavior_paths[i]) as RLBehavior
		var named := behavior.get_display_name() if behavior != null else ""
		behavior_picker.add_item("%s · %s" % [named, _behavior_paths[i].get_file()] if not named.is_empty() else _behavior_paths[i].get_file())
		behavior_picker.set_item_tooltip(i, _behavior_paths[i])
		if preferred < 0 and (playing.has(_behavior_paths[i]) or not _behavior_hint.is_empty() and named == _behavior_hint):
			preferred = i
	behavior_picker.disabled = _behavior_paths.is_empty()
	if preferred >= 0:
		behavior_picker.select(preferred)


## The behavior files that already hold the model of the project this dialog is about.
func _behaviors_playing_the_model() -> PackedStringArray:
	var playing := PackedStringArray()
	if run == null:
		for user in ModelUsers.of(project_model, ProjectDependencies.scan(project_root)):
			if user.kind == ModelUser.Kind.BEHAVIOR_FILE:
				playing.append(user.path)
	return playing


func _behavior_index() -> int:
	return behavior_picker.selected if behavior_picker.item_count > 0 else -1


func _target_path(behavior_path: String, model: RunModel) -> String:
	if run == null:
		return project_model
	return UseModelPlan.default_target(behavior_path, run, model) if model != null and not behavior_path.is_empty() else ""


func _changed() -> void:
	var made: UseModelPlan = plan()
	_target_caption.text = "Copied to" if made.copies_the_model() else "Used from"
	target_label.text = made.target_path
	target_label.tooltip_text = made.target_path
	note_label.text = _note(made)
	refresh()


func _note(made: UseModelPlan) -> String:
	if made.behavior_path.is_empty():
		return ""
	var behavior := ResourceLoader.load(made.behavior_path) as RLBehavior
	var lines := PackedStringArray(["%s plays this model from now on." % made.behavior_path.get_file()])
	if behavior != null and behavior.model != null:
		lines[0] += " The model it plays now is replaced."
	if made.copies_the_model() and FileAccess.file_exists(made.target_path):
		lines.append(OVERWRITES)
	return "\n".join(lines)
