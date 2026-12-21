@tool
extends VBoxContainer
## One lesson in the curriculum editor: its name with move and remove buttons, its goal (added or removed here) and the
## parameters it sets. Preloaded, no class_name.

const GoalEditor := preload("res://addons/godot_rl/training/Curriculum/inspector/goal_editor.gd")
const ValuesEditor := preload("res://addons/godot_rl/training/Curriculum/inspector/values_editor.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

signal move_requested(by: int)
signal remove_requested

const GOAL_CAPTION := "Goal"
const ADD_GOAL := "Add goal"
const REMOVE_GOAL := "Remove goal"
const MOVE_UP_ICON := &"MoveUp"
const MOVE_DOWN_ICON := &"MoveDown"
const REMOVE_ICON := &"Remove"

var lesson: RLLesson
var name_edit := LineEdit.new()
var up := Button.new()
var down := Button.new()
var remove := Button.new()
var goal_button := Button.new()
var goal_editor := GoalEditor.new()
var values_editor := ValuesEditor.new()
## (object, property, value) -> void
var apply := Callable()


func _init() -> void:
	var header := HBoxContainer.new()
	add_child(header)
	name_edit.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	name_edit.text_submitted.connect(func(text: String) -> void: apply.call(lesson, &"name", text))
	name_edit.focus_exited.connect(func() -> void:
		if name_edit.text != lesson.name:
			apply.call(lesson, &"name", name_edit.text))
	header.add_child(name_edit)
	_make_button(up, "Move the lesson earlier", func() -> void: move_requested.emit(-1), header)
	_make_button(down, "Move the lesson later", func() -> void: move_requested.emit(1), header)
	_make_button(remove, "Remove the lesson", func() -> void: remove_requested.emit(), header)
	var goal_row := HBoxContainer.new()
	add_child(goal_row)
	var goal_caption := Label.new()
	goal_caption.text = GOAL_CAPTION
	goal_row.add_child(goal_caption)
	goal_button.pressed.connect(_toggle_goal)
	goal_row.add_child(goal_button)
	add_child(goal_editor)
	add_child(values_editor)


func bind(lesson_: RLLesson, index: int, schema: RLSchema, apply_: Callable, metrics: Callable) -> void:
	lesson = lesson_
	apply = apply_
	name_edit.text = lesson.name
	name_edit.placeholder_text = "Lesson %d" % (index + 1)
	goal_editor.apply = apply
	goal_editor.metrics_provider = metrics
	_show_goal()
	values_editor.apply = apply
	values_editor.bind(lesson, schema)


## Shows the lesson's name again (after an undo).
func sync() -> void:
	if name_edit.text != lesson.name:
		name_edit.text = lesson.name


func _show_goal() -> void:
	goal_button.text = ADD_GOAL if lesson.goal == null else REMOVE_GOAL
	goal_editor.bind(lesson.goal)


func _toggle_goal() -> void:
	apply.call(lesson, &"goal", RLLessonGoal.new() if lesson.goal == null else null)
	_show_goal()


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED or what == NOTIFICATION_ENTER_TREE:
		up.icon = RLTheme.icon(self, MOVE_UP_ICON)
		down.icon = RLTheme.icon(self, MOVE_DOWN_ICON)
		remove.icon = RLTheme.icon(self, REMOVE_ICON)


func _make_button(button: Button, tip: String, pressed: Callable, parent: Control) -> void:
	button.flat = true
	button.tooltip_text = tip
	button.pressed.connect(pressed)
	parent.add_child(button)
