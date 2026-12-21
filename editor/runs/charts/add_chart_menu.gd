@tool
extends MenuButton
## The Charts toolbar's "+ Chart": one item per kind of chart found (every RLChartEntry subclass that is_available() in
## this editor, named by its menu_label()), then "Hidden charts ▸" (the built-in charts the user hid, by their titles;
## choosing one shows it again; disabled while none is hidden), then "Reset layout…". The kinds and the hidden charts
## are found again each time the menu opens. Choosing a kind emits kind_chosen(), a hidden chart unhide_chosen(), Reset
## reset_chosen(). Items are told apart by id. Preloaded, no class_name.

const GlobalClasses := preload("res://addons/godot_rl/runtime/global_classes.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

signal kind_chosen(kind: Script)
signal unhide_chosen(metric_name: StringName)
signal reset_chosen()

## The ids of the items that are not a kind (a kind's id is its index in `kinds`).
enum Fixed { HIDDEN = 1 << 20, RESET }

const TEXT := "Chart"
## The text without the editor's Add icon.
const FALLBACK_TEXT := "+ Chart"
const ICON := &"Add"
const TOOLTIP := "Add a chart to every run's Charts tab in this project"
const HIDDEN_LABEL := "Hidden charts"
const RESET_LABEL := "Reset layout…"

## The kinds listed, in menu order (the item with id i adds kinds[i]).
var kinds: Array[Script] = []
## The hidden charts' submenu; the item with id i shows hidden_names[i] again.
var hidden_menu := PopupMenu.new()
var hidden_names: Array[StringName] = []

var _context: RLEditorContext
## Metric name -> title, of the built-in charts that are hidden now: asked each time the menu opens.
var _hidden_titles: Callable


func _init(context: RLEditorContext, hidden_titles: Callable) -> void:
	_context = context
	_hidden_titles = hidden_titles
	flat = false
	tooltip_text = TOOLTIP
	text = FALLBACK_TEXT
	about_to_popup.connect(list_kinds)
	get_popup().id_pressed.connect(_on_id_pressed)
	hidden_menu.id_pressed.connect(func(id: int) -> void: unhide_chosen.emit(hidden_names[id]))
	list_kinds()


## Finds the kinds of chart again and lists them, then the hidden charts, then Reset layout….
func list_kinds() -> void:
	var popup := get_popup()
	popup.clear()
	kinds.clear()
	for script in GlobalClasses.of_kind(RLChartEntry):
		var kind: RLChartEntry = script.new()
		if kind.is_available(_context):
			popup.add_item(kind.menu_label(), kinds.size())
			kinds.append(script)
	popup.add_separator()
	_list_hidden()
	popup.add_submenu_node_item(HIDDEN_LABEL, hidden_menu, Fixed.HIDDEN)
	popup.set_item_disabled(popup.get_item_index(Fixed.HIDDEN), hidden_names.is_empty())
	popup.add_item(RESET_LABEL, Fixed.RESET)


## The labels of the menu's items, in order (the separator as an empty one).
func item_labels() -> PackedStringArray:
	return _labels_of(get_popup())


## The titles of the hidden charts' submenu, in order.
func hidden_labels() -> PackedStringArray:
	return _labels_of(hidden_menu)


## Whether the Hidden charts item can be chosen (a chart is hidden).
func hidden_enabled() -> bool:
	var popup := get_popup()
	return not popup.is_item_disabled(popup.get_item_index(Fixed.HIDDEN))


## Chooses the item labelled `label`, as a click on it does.
func choose(label: String) -> void:
	var popup := get_popup()
	var index := item_labels().find(label)
	if index >= 0:
		popup.id_pressed.emit(popup.get_item_id(index))


## Chooses the hidden chart titled `title` in the submenu, as a click on it does.
func choose_hidden(title: String) -> void:
	var index := hidden_labels().find(title)
	if index >= 0:
		hidden_menu.id_pressed.emit(hidden_menu.get_item_id(index))


func _list_hidden() -> void:
	hidden_menu.clear()
	hidden_names.clear()
	var titles: Dictionary = _hidden_titles.call()
	for metric_name: StringName in titles:
		hidden_menu.add_item(titles[metric_name], hidden_names.size())
		hidden_names.append(metric_name)


func _labels_of(menu: PopupMenu) -> PackedStringArray:
	var found := PackedStringArray()
	for i in menu.item_count:
		found.append(menu.get_item_text(i))
	return found


func _on_id_pressed(id: int) -> void:
	if id == Fixed.RESET:
		reset_chosen.emit()
	elif id >= 0 and id < kinds.size():
		kind_chosen.emit(kinds[id])


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		var has_icon := RLTheme.has_icon(self, ICON)
		icon = RLTheme.icon(self, ICON) if has_icon else null
		text = TEXT if has_icon else FALLBACK_TEXT
