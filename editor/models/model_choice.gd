@tool
extends VBoxContainer
## One choice of the export dialog's "Which model": a kind of model file the run kept, as a radio button with what the
## kind says about itself under it. A kind the run keeps once per lesson also has a picker of the lessons. Preloaded, no
## class_name.

const RunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const RunModel := preload("res://addons/godot_rl/editor/common/run_model.gd")

## The choice or the lesson picked changed.
signal changed()

var kind: RLRunModelKind
var option := CheckBox.new()
var picker := OptionButton.new()
var explanation := Label.new()

var _models: Array[RunModel] = []


func _init(kind_: RLRunModelKind, group: ButtonGroup) -> void:
	kind = kind_
	option.button_group = group
	option.toggled.connect(func(_on: bool) -> void: changed.emit())
	picker.item_selected.connect(func(_index: int) -> void: changed.emit())
	var row := HBoxContainer.new()
	row.add_child(option)
	if kind.is_per_lesson():
		row.add_child(picker)
	add_child(row)
	add_child(explanation)


## Reads the run's models of the kind: the choice is left out when the run has none.
func describe(run: RunFolder) -> void:
	_models = kind.models_in(run.path)
	picker.clear()
	for candidate in _models:
		picker.add_item(candidate.label())
	var detail := kind.choice_detail(run)
	option.text = "%s   %s" % [kind.label(), detail] if not detail.is_empty() else kind.label()
	explanation.text = kind.choice_explanation(run)
	option.tooltip_text = explanation.text
	visible = not _models.is_empty()
	update_picker()


func is_available() -> bool:
	return not _models.is_empty()


func is_chosen() -> bool:
	return option.button_pressed


## The model the choice stands for (the picked lesson's for a per-lesson kind), or null when the run has none.
func model() -> RunModel:
	if _models.is_empty():
		return null
	return _models[maxi(picker.selected, 0)] if kind.is_per_lesson() else _models[0]


## Chooses this kind and, for a per-lesson kind, the lesson of `wanted`.
func choose(wanted: RunModel) -> void:
	option.button_pressed = true
	for i in _models.size():
		if wanted != null and _models[i].path == wanted.path:
			picker.select(i)
	update_picker()


## The lessons can be picked while this kind is the chosen one.
func update_picker() -> void:
	picker.disabled = not option.button_pressed
