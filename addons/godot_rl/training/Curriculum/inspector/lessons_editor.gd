@tool
extends VBoxContainer
## The lesson editor of an RLCurriculum: the parameters of its parameter script with their ranges, the base values every
## lesson starts from, and the lessons in order, each with its goal and the values it sets. A game developer picks the
## parameter script (a row above this editor) and edits everything here with typed widgets: no dictionary is written
## and no parameter name is typed. Every change is one undoable step on the resource, whose saved form stays the
## plain .tres of lessons, goals and distributions. Preloaded, no class_name.

const RLLessonPanel := preload("res://addons/godot_rl/training/Curriculum/inspector/lesson_panel.gd")
const ValuesEditor := preload("res://addons/godot_rl/training/Curriculum/inspector/values_editor.gd")
const RLSectionHeader := preload("res://addons/godot_rl/editor/ui/section_header.gd")
const AccentFrame := preload("res://addons/godot_rl/editor/ui/accent_frame.gd")
const PropertyEdit := preload("res://addons/godot_rl/editor/inspectors/support/property_edit.gd")

const NO_SCRIPT := "Pick the parameter script above: its variables are what the lessons set."
const PARAMETERS := "Parameters"
const BASE := "Base"
const LESSONS := "Lessons"
const ADD_LESSON := "Add lesson"

var curriculum: RLCurriculum
var context: RLEditorContext
## () -> PackedStringArray: the metrics the scene's agents declare.
var metrics_provider := Callable()

var add_button := Button.new()
var base_editor := ValuesEditor.new()
var panels: Array[RLLessonPanel] = []
var parameters_label := Label.new()
var _schema: RLSchema
var _built_signature := ""
## The base and the lessons whose `changed` this editor follows (an undo of a lesson's goal or values announces it
## there).
var _followed: Array[RLLesson] = []


func bind(curriculum_: RLCurriculum, context_: RLEditorContext) -> void:
	curriculum = curriculum_
	context = context_
	if not curriculum.changed.is_connected(_on_changed):
		curriculum.changed.connect(_on_changed)
	_rebuild()


func _rebuild() -> void:
	for child in get_children():
		remove_child(child)
		child.queue_free()
	panels.clear()
	_follow_lessons()
	_schema = RLSchema.of_params(curriculum.param_set) if curriculum.param_set != null else null
	_built_signature = _signature()
	if _schema == null:
		var hint := Label.new()
		hint.text = NO_SCRIPT
		hint.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		add_child(hint)
		return
	parameters_label = Label.new()
	parameters_label.text = "%s: %s" % [curriculum.param_set.resource_path.get_file(), ", ".join(_parameter_texts())]
	parameters_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	add_child(RLSectionHeader.new(PARAMETERS))
	add_child(parameters_label)
	add_child(RLSectionHeader.new(BASE))
	base_editor = ValuesEditor.new()
	base_editor.apply = _apply
	base_editor.lesson_provider = _make_base
	base_editor.bind(curriculum.base, _schema)
	add_child(base_editor)
	add_child(RLSectionHeader.new(LESSONS))
	for i in curriculum.lessons.size():
		_add_panel(i)
	add_button = Button.new()
	add_button.text = ADD_LESSON
	add_button.pressed.connect(_add_lesson)
	add_child(add_button)


func _add_panel(index: int) -> void:
	var panel := RLLessonPanel.new()
	panel.bind(curriculum.lessons[index], index, _schema, _apply, _metrics)
	panel.move_requested.connect(func(by: int) -> void: _move(index, by))
	panel.remove_requested.connect(func() -> void: _remove(index))
	panels.append(panel)
	var frame := AccentFrame.new()
	frame.add_child(panel)
	add_child(frame)


func _parameter_texts() -> PackedStringArray:
	var texts := PackedStringArray()
	for field in _schema.fields:
		var range_text := ""
		if field.space_discrete and field.kind.id == &"enum":
			range_text = " (%s)" % ", ".join(field.labels)
		elif field.space_discrete:
			range_text = " (%s)" % ("on/off" if field.kind.id == &"bool" else "%d … %d" % [field.choice_values[0], field.choice_values[-1]])
		elif is_finite(field.low) and is_finite(field.high):
			range_text = " (%s … %s)" % [str(field.low).trim_suffix(".0"), str(field.high).trim_suffix(".0")]
		texts.append("%s%s" % [field.label, range_text])
	return texts


func _apply(object: Object, property: StringName, value: Variant) -> void:
	PropertyEdit.set_value(context, object, property, value)


func _metrics() -> PackedStringArray:
	return metrics_provider.call() if metrics_provider.is_valid() else PackedStringArray()


func _make_base() -> RLLesson:
	var lesson := RLLesson.new()
	_apply(curriculum, &"base", lesson)
	return lesson


func _add_lesson() -> void:
	var next := _lessons_copy()
	var lesson := RLLesson.new()
	lesson.name = "Lesson %d" % (next.size() + 1)
	next.append(lesson)
	_apply(curriculum, &"lessons", next)
	_rebuild()


func _remove(index: int) -> void:
	var next := _lessons_copy()
	next.remove_at(index)
	_apply(curriculum, &"lessons", next)
	_rebuild()


func _move(index: int, by: int) -> void:
	var target := index + by
	if target < 0 or target >= curriculum.lessons.size():
		return
	var next := _lessons_copy()
	var moved := next[index]
	next[index] = next[target]
	next[target] = moved
	_apply(curriculum, &"lessons", next)
	_rebuild()


func _lessons_copy() -> Array[RLLesson]:
	var copy: Array[RLLesson] = []
	copy.append_array(curriculum.lessons)
	return copy


## An undo or a change from elsewhere: the editor is made again only when the lessons, their goals and value kinds or
## the parameters it shows differ; otherwise the panels show the lessons' names again.
func _on_changed() -> void:
	if _signature() != _built_signature:
		_rebuild()
		return
	for panel in panels:
		panel.sync()


func _follow_lessons() -> void:
	for lesson in _followed:
		if is_instance_valid(lesson) and lesson.changed.is_connected(_on_changed):
			lesson.changed.disconnect(_on_changed)
	_followed.clear()
	var shown: Array[RLLesson] = [curriculum.base]
	shown.append_array(curriculum.lessons)
	for lesson in shown:
		if lesson != null and not lesson.changed.is_connected(_on_changed):
			lesson.changed.connect(_on_changed)
			_followed.append(lesson)


func _signature() -> String:
	var parts := PackedStringArray([str(curriculum.param_set.resource_path if curriculum.param_set != null else ""),
			str(curriculum.base.get_instance_id()) if curriculum.base != null else "-"])
	for lesson in curriculum.lessons:
		parts.append(_lesson_signature(lesson))
	return "|".join(parts)


func _lesson_signature(lesson: RLLesson) -> String:
	var parts := PackedStringArray([str(lesson.get_instance_id()), str(lesson.goal.get_instance_id()) if lesson.goal != null else "-"])
	for param in lesson.values:
		parts.append("%s:%d" % [param, lesson.values[param].get_script().get_instance_id() if lesson.values[param] != null else 0])
	return ",".join(parts)
