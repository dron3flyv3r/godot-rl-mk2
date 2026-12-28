@tool
extends RLPlanDialog
## The Record dialog: which scene plays, with which model, when it stops, and whether to watch it. It opens with what was used last.
## A scene whose sensors read drawn pixels needs the game's window, so its box is on and locked. Preloaded, no class_name.

const RLRecordPlan := preload("res://addons/godot_rl/editor/tools/makers/recording/record_plan.gd")
const RLRecordValues := preload("res://addons/godot_rl/editor/tools/makers/recording/record_values.gd")
const RecordingSize := preload("res://addons/godot_rl/editor/tools/makers/recording/recording_size.gd")
const BehaviorScenes := preload("res://addons/godot_rl/editor/common/behavior_scenes.gd")
const EditorLaunches := preload("res://addons/godot_rl/editor/common/editor_launches.gd")
const RLRecordingAmount := preload("res://addons/godot_rl/editor/tools/makers/recording/recording_amount.gd")
const RLToolPort := preload("res://addons/godot_rl/editor/tools/tool_port.gd")

const TITLE := "Record what the agent sees"
const OTHER_SCENE := "Other scene…"
const NO_SCENE := "No scene"
const NEEDS_WINDOW := "This model sees a camera picture, so the game needs a window. "
const WINDOW_NOTE := "The window opens in front of the editor. You can click back and go on working, but do not minimize it."
const SIZE_NOTE := "The recording takes about %s."
const SIZE_BY_STEPS_NOTE := "The recording takes about %s for every 1,000 steps."
const SIZED_STEPS := 1000
const UNIT_NOTE := "Episodes, to compare models. Steps, to look at what the agent saw."
const WIDTH_IN_LINES := 24.0

var scene_picker := OptionButton.new()
var model_picker := OptionButton.new()
var amount: RLRecordingAmount
var window_check := CheckBox.new()
var slow_check := CheckBox.new()

var _asked: RLToolInputAsk
var _values: RLRecordValues
var _header: RLModelHeader
var _behavior := ""
var _scene := ""
## The scenes whose agents have the behavior, and those and the ones the user chose.
var _with_behavior := PackedStringArray()
var _scenes := PackedStringArray()
## Scene -> whether its game needs a window; finding out opens the scene.
var _needs_window: Dictionary[String, bool] = {}
## What the user wants, also while the box is locked.
var _wants_window := false
var _file_dialog := FileDialog.new()


## Offers `models` (label by file), `chosen` first shown.
func _init(context_: RLEditorContext, asked: RLToolInputAsk, models: Dictionary[String, String], chosen: String) -> void:
	super(context_)
	_asked = asked
	_values = RLRecordValues.new(context.editor)
	title = TITLE
	ok_button_text = "Record"
	width_in_lines = WIDTH_IN_LINES
	_wants_window = _values.shows_window
	amount = RLRecordingAmount.new(_values.unit, _values.steps, _values.episodes)
	for picker: OptionButton in [scene_picker, model_picker]:
		picker.fit_to_longest_item = false
		picker.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	add_row("Scene", scene_picker)
	add_row("Model", model_picker)
	add_row("Stop after", amount)
	add_row("", make_heading(UNIT_NOTE))
	add_row("", window_check)
	add_row("", slow_check)
	finish_rows()
	for path in models:
		_add_item(model_picker, models[path], path)
		if path == chosen:
			model_picker.select(model_picker.item_count - 1)
	window_check.text = "Show the game's window"
	slow_check.text = "Slow it down so I can watch"
	slow_check.button_pressed = _values.is_slow
	_file_dialog.access = FileDialog.ACCESS_RESOURCES
	_file_dialog.file_mode = FileDialog.FILE_MODE_OPEN_FILE
	_file_dialog.add_filter("*.tscn, *.scn", "Scenes")
	add_child(_file_dialog)
	_read_model()
	_connect_controls()


func plan() -> RLPlan:
	var made := RLRecordPlan.new()
	var state := context.tools.state()
	made.has_dotnet = EditorLaunches.is_available() and state != RLToolPort.RLState.NO_DOTNET
	made.is_built = state != RLToolPort.RLState.NOT_BUILT
	made.is_game_running = context.hub.is_busy()
	made.scene = _scene
	made.model = _chosen_model()
	made.header = _header
	made.behavior = _behavior
	made.has_behavior = _with_behavior.has(_scene)
	made.steps = amount.number_of(RLRecordingAmount.RLUnit.STEPS)
	made.episodes = amount.number_of(RLRecordingAmount.RLUnit.EPISODES) if _counts_episodes() else 0
	made.is_window_needed = _is_window_needed()
	made.shows_window = _wants_window
	made.is_slow = slow_check.button_pressed
	made.runs_folder = _asked.runs_folder()
	return made


func refresh() -> void:
	var made := plan() as RLRecordPlan
	window_check.set_pressed_no_signal(made.has_window())
	window_check.disabled = made.is_window_needed or made.is_slow
	var notes := PackedStringArray()
	if made.has_window():
		notes.append((NEEDS_WINDOW if made.is_window_needed else "") + WINDOW_NOTE)
	if made.header != null:
		notes.append(_size_note(made))
	note_label.text = " ".join(notes)
	super()


## Shows `scene` as the chosen one, also when it is not among those found.
func choose_scene(scene: String) -> void:
	_scene = scene
	if not scene.is_empty() and not _scenes.has(scene):
		_scenes.append(scene)
	_fill_scenes()
	refresh()


func _connect_controls() -> void:
	scene_picker.item_selected.connect(_on_scene_picked)
	model_picker.item_selected.connect(func(_index: int) -> void:
		_read_model()
		refresh())
	amount.changed.connect(refresh)
	window_check.toggled.connect(func(is_on: bool) -> void:
		_wants_window = is_on
		refresh())
	slow_check.toggled.connect(func(_is_on: bool) -> void: refresh())
	_file_dialog.file_selected.connect(choose_scene)
	context.hub.launch_changed.connect(refresh)
	performed.connect(_remember)


func _counts_episodes() -> bool:
	return amount.unit_shown() == RLRecordingAmount.RLUnit.EPISODES


## How long an episode is, nobody knows yet.
func _size_note(made: RLRecordPlan) -> String:
	if _counts_episodes():
		return SIZE_BY_STEPS_NOTE % RecordingSize.text(made.bytes_of(SIZED_STEPS))
	return SIZE_NOTE % RecordingSize.text(made.bytes_of(made.steps))


## Another model may be of another behavior, which other scenes have.
func _read_model() -> void:
	var problems: Array[RLDiagnostic] = []
	var model := RLModel.load_file(_chosen_model(), problems)
	_header = model.header if model != null else null
	var behavior := _header.trained_as() if _header != null else ""
	if behavior == _behavior and not behavior.is_empty() and not _scenes.is_empty():
		return
	_behavior = behavior
	_with_behavior = BehaviorScenes.of(behavior, context.project_root) if not behavior.is_empty() else PackedStringArray()
	_scenes = _with_behavior.duplicate() if not behavior.is_empty() \
			else BehaviorScenes.playing(ProjectSettings.localize_path(_chosen_model()), context.project_root)
	var last := _values.scene_of(behavior)
	if ResourceLoader.exists(last) and not _scenes.has(last):
		_scenes.append(last)
	_scene = last if _scenes.has(last) else _scenes[0] if not _scenes.is_empty() else ""
	_fill_scenes()


func _fill_scenes() -> void:
	scene_picker.clear()
	var names := Array(_scenes).map(func(scene: String) -> String: return scene.get_file())
	for scene in _scenes:
		var is_named_twice := names.count(scene.get_file()) > 1
		_add_item(scene_picker, scene.get_base_dir().get_file().path_join(scene.get_file()) if is_named_twice else scene.get_file(), scene)
	if _scene.is_empty():
		_add_item(scene_picker, NO_SCENE, "")
	_add_item(scene_picker, OTHER_SCENE, null)
	scene_picker.select(maxi(_scenes.find(_scene), 0))
	scene_picker.tooltip_text = _scene


## `value` null is the item that opens the file dialog.
func _add_item(picker: OptionButton, text: String, value: Variant) -> void:
	picker.add_item(text)
	picker.set_item_metadata(picker.item_count - 1, value)


func _on_scene_picked(index: int) -> void:
	var picked: Variant = scene_picker.get_item_metadata(index)
	if picked == null:
		_file_dialog.popup_centered_ratio(0.5)
		picked = _scene
	choose_scene(picked)


func _chosen_model() -> String:
	return model_picker.get_selected_metadata() if model_picker.selected >= 0 else ""


func _is_window_needed() -> bool:
	if _scene.is_empty():
		return false
	if not _needs_window.has(_scene):
		_needs_window[_scene] = EditorLaunches.needs_window(context, _scene)
	return _needs_window[_scene]


func _remember(made: RLRecordPlan) -> void:
	_values.unit = amount.unit_shown()
	_values.steps = made.steps
	_values.episodes = amount.number_of(RLRecordingAmount.RLUnit.EPISODES)
	_values.shows_window = _wants_window
	_values.is_slow = made.is_slow
	_values.save(made.behavior, made.scene)
