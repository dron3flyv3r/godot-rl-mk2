@tool
class_name RLPlayAgainstDialog
extends RLPlanDialog
## The Play against dialog of a run's Matches tab: the scene, the side the opponent plays, and who plays the other one.
## Confirming performs its PlayAgainstPlan. Open it with open_for().

const PlayAgainstPlan := preload("res://addons/godot_rl/editor/runs/matches/play_against_plan.gd")
const RLRunSides := preload("res://addons/godot_rl/editor/runs/matches/run_sides.gd")
const RLVersionTable := preload("res://addons/godot_rl/editor/runs/matches/version_table.gd")
const RLSceneSides := preload("res://addons/godot_rl/editor/common/scene_sides.gd")

const YOU_HINT := "Through the agent's _heuristic(), where you read the keys. If you wrote a bot there, the bot plays."
const NOTE := "Runs the scene at normal speed. Nothing is trained, and your scene and behaviors stay as they are."

var scene_edit := LineEdit.new()
var scene_button := Button.new()
var side_picker := OptionButton.new()
var you_check := CheckBox.new()
var newest_check := CheckBox.new()

var _run_path := ""
var _behaviors := PackedStringArray()
var _folder := ""
var _sides: Array[RLSceneSides.RLSceneSide] = []
var _question: Label
var _file_dialog := FileDialog.new()


static func open_for(context_: RLEditorContext, sides: RLRunSides, side: RLRunSides.RLRunSide, opponent: RLVersionTable.RLOpponentCell) -> RLPlayAgainstDialog:
	var dialog := RLPlayAgainstDialog.new(context_)
	dialog.title = "Play against %s" % opponent.name
	dialog._run_path = sides.run_path()
	dialog._behaviors = side.line_up.behaviors
	dialog._folder = opponent.folder
	if opponent.folder.is_empty():
		dialog._let_the_newest_play("%s is your _heuristic() already." % opponent.name)
	dialog.scene_edit.text = RLSceneSides.scene_of_a_match(sides.entry.run.scene)
	dialog._read_scene()
	dialog.open()
	return dialog


func _init(context_: RLEditorContext = null) -> void:
	super(context_)
	ok_button_text = "Play"
	caption_width_in_lines = 8.0
	var scene_box := HBoxContainer.new()
	scene_edit.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	scene_edit.text_changed.connect(func(_text: String) -> void: _read_scene())
	scene_button.tooltip_text = "Pick a scene"
	scene_button.pressed.connect(func() -> void: _file_dialog.popup_centered_ratio(0.5))
	scene_box.add_child(scene_edit)
	scene_box.add_child(scene_button)
	side_picker.item_selected.connect(func(_index: int) -> void: _changed())
	var group := ButtonGroup.new()
	you_check.text = "You"
	newest_check.text = "The newest agent (you watch)"
	var rivals := VBoxContainer.new()
	you_check.button_group = group
	you_check.button_pressed = true
	for check: CheckBox in [you_check, newest_check]:
		check.button_group = group
		check.toggled.connect(func(_on: bool) -> void: _changed())
		rivals.add_child(check)
	you_check.tooltip_text = YOU_HINT
	add_row("Scene", scene_box)
	add_row("It plays", side_picker)
	_question = add_row("Who plays the other side?", rivals).get_child(0)
	_question.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	finish_rows()
	_file_dialog.access = FileDialog.ACCESS_RESOURCES
	_file_dialog.file_mode = FileDialog.FILE_MODE_OPEN_FILE
	_file_dialog.add_filter("*.tscn, *.scn", "Scenes")
	_file_dialog.file_selected.connect(func(path: String) -> void:
		scene_edit.text = path
		_read_scene())
	add_child(_file_dialog)
	scene_button.icon = RLTheme.icon(scene_button, &"Folder")


func plan() -> RLPlan:
	var made := PlayAgainstPlan.new()
	made.run_path = _run_path
	made.scene = scene_edit.text
	made.sides = _sides
	made.behaviors = _behaviors
	made.folder = _folder
	made.side = side_picker.get_selected_id() if side_picker.item_count > 0 else -1
	made.rival = PlayAgainstPlan.Rival.YOU if you_check.button_pressed else PlayAgainstPlan.Rival.NEWEST
	return made


func _let_the_newest_play(why: String) -> void:
	you_check.disabled = true
	you_check.tooltip_text = why
	newest_check.button_pressed = true


func _read_scene() -> void:
	_sides = RLSceneSides.of(scene_edit.text)
	side_picker.clear()
	for i in range(_sides.size() - 1, -1, -1):
		if _sides[i].has_all(_behaviors):
			side_picker.add_item(_sides[i].name, i)
	_changed()


func _changed() -> void:
	var others := PackedStringArray()
	for i in _sides.size():
		if side_picker.item_count > 0 and i != side_picker.get_selected_id():
			others.append(_sides[i].name)
	_question.text = "Who plays %s?" % others[0] if not others.is_empty() else "Who plays the other side?"
	note_label.text = (YOU_HINT + "\n" if you_check.button_pressed else "") + NOTE
	refresh()
