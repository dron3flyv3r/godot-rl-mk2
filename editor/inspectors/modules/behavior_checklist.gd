@tool
extends "res://addons/godot_rl/editor/ui/object_row.gd"
## The behaviors an Academy module applies to, as a check box for each behavior the scene's agents use (and for any other
## behavior the module already names): a ticked behavior is covered, and with none ticked the module covers all of them.
## Every change goes through `apply` (object, property, value), which the owner makes undoable. Preloaded, no
## class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

const ALL_BEHAVIORS := "No behavior ticked: the module covers all behaviors."

## (object, property, value) -> void: how a change is applied; empty: set directly.
var apply := Callable()

var _module: Object
var _property: StringName
var _column := VBoxContainer.new()
var _note := Label.new()
var _boxes: Array[CheckBox] = []
var _behaviors: Array[RLBehavior] = []


func _init() -> void:
	_column.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_note.text = ALL_BEHAVIORS
	_note.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	add_child(_column)


## Lists `available` and the behaviors `property` of `module` holds already.
func bind(module: Object, property: StringName, available: Array[RLBehavior]) -> void:
	_module = module
	_property = property
	_behaviors.clear()
	_behaviors.append_array(available)
	for held in _held():
		if not _behaviors.has(held):
			_behaviors.append(held)
	for child in _column.get_children():
		_column.remove_child(child)
		child.queue_free()
	_boxes.clear()
	for behavior in _behaviors:
		var box := CheckBox.new()
		box.text = behavior.get_display_name()
		box.tooltip_text = behavior.resource_path
		box.toggled.connect(func(_on: bool) -> void: _change())
		_boxes.append(box)
		_column.add_child(box)
	_column.add_child(_note)
	refresh()


## The behaviors with a check box, in order.
func behaviors() -> Array[RLBehavior]:
	return _behaviors


func box_of(behavior: RLBehavior) -> CheckBox:
	var at := _behaviors.find(behavior)
	return _boxes[at] if at >= 0 else null


func note_text() -> String:
	return _note.text if _note.visible else ""


func refresh() -> void:
	var held := _held()
	for i in _boxes.size():
		_boxes[i].set_pressed_no_signal(held.has(_behaviors[i]))
	_note.visible = held.is_empty()
	_style()


func _held() -> Array[RLBehavior]:
	var held: Array[RLBehavior] = []
	for behavior in _module.get(_property):
		if behavior != null:
			held.append(behavior)
	return held


func _change() -> void:
	var next: Array[Resource] = []
	for i in _boxes.size():
		if _boxes[i].button_pressed:
			next.append(_behaviors[i])
	if apply.is_valid():
		apply.call(_module, _property, next)
	else:
		_module.set(_property, next)
	refresh()


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		_style()


func _style() -> void:
	var dim := RLTheme.dim_text(_note)
	if _note.get_theme_color(&"font_color") != dim:
		_note.add_theme_color_override(&"font_color", dim)
