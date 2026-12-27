@tool
extends PanelContainer
## A row of options of which one is chosen (Runs / Models, Steps / Time), drawn as the editor draws its own
## button groups: flat toggle buttons in one ButtonGroup. Options are told apart by index, in the order added.
## Preloaded, no class_name.

signal selected_changed(index: int)

const ID_META := &"option_id"

var _row := HBoxContainer.new()
var _group := ButtonGroup.new()


func _init() -> void:
	theme_type_variation = &"PanelContainerButtonGroup"
	add_child(_row)


## Adds an option with the id `id` (its index when none is given); returns its index. The first option starts chosen.
func add_option(text: String, icon: Texture2D = null, id := -1) -> int:
	var button := Button.new()
	button.text = text
	button.icon = icon
	button.toggle_mode = true
	button.button_group = _group
	button.theme_type_variation = &"FlatButton"
	button.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	var index := _row.get_child_count()
	button.set_meta(ID_META, index if id < 0 else id)
	button.toggled.connect(func(on: bool) -> void:
		if on:
			selected_changed.emit(index))
	_row.add_child(button)
	if index == 0:
		button.set_pressed_no_signal(true)
	return index


func option_count() -> int:
	return _row.get_child_count()


func option_text(index: int) -> String:
	return (_row.get_child(index) as Button).text


## The chosen option's index; -1 before any was added.
func selected() -> int:
	var pressed := _group.get_pressed_button()
	return pressed.get_index() if pressed != null else -1


## Chooses `index`; selected_changed is emitted only when the choice changes.
func select(index: int) -> void:
	if index >= 0 and index < option_count() and index != selected():
		(_row.get_child(index) as Button).button_pressed = true


func set_option_disabled(index: int, disabled: bool) -> void:
	(_row.get_child(index) as Button).disabled = disabled


## The id of the option at `index`.
func id_at(index: int) -> int:
	return _row.get_child(index).get_meta(ID_META)


## The chosen option's id; -1 before any was added.
func selected_id() -> int:
	var index := selected()
	return id_at(index) if index >= 0 else -1


## Chooses the option with the id `id`.
func select_id(id: int) -> void:
	select(index_of_id(id))


## The index of the option with the id `id`; -1 when none has it.
func index_of_id(id: int) -> int:
	for i in option_count():
		if id_at(i) == id:
			return i
	return -1


func set_option_icon(index: int, icon: Texture2D) -> void:
	(_row.get_child(index) as Button).icon = icon


## Hides the option `index` (it leaves no gap) or shows it again.
func set_option_hidden(index: int, is_hidden: bool) -> void:
	(_row.get_child(index) as Button).visible = not is_hidden


func is_option_hidden(index: int) -> bool:
	return not (_row.get_child(index) as Button).visible
