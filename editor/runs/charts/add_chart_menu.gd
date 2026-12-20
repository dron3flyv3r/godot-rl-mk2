@tool
extends MenuButton
## The Charts toolbar's "+ Chart": one item per kind of chart found (every RLChartEntry subclass that is_available() in
## this editor, named by its menu_label()), then "Reset layout…". The kinds are found again each time the menu opens.
## Choosing a kind emits kind_chosen(), Reset reset_chosen(). Preloaded, no class_name.

const GlobalClasses := preload("res://addons/godot_rl/runtime/global_classes.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

signal kind_chosen(kind: Script)
signal reset_chosen()

const TEXT := "Chart"
## The text without the editor's Add icon.
const FALLBACK_TEXT := "+ Chart"
const ICON := &"Add"
const TOOLTIP := "Add a chart to every run's Charts tab in this project"
const RESET_LABEL := "Reset layout…"

## The kinds listed, in menu order (the item at index i adds kinds[i]).
var kinds: Array[Script] = []

var _context: RLEditorContext


func _init(context: RLEditorContext) -> void:
	_context = context
	flat = false
	tooltip_text = TOOLTIP
	text = FALLBACK_TEXT
	about_to_popup.connect(list_kinds)
	get_popup().index_pressed.connect(_on_index_pressed)
	list_kinds()


## Finds the kinds of chart again and lists them, then Reset layout….
func list_kinds() -> void:
	var popup := get_popup()
	popup.clear()
	kinds.clear()
	for script in GlobalClasses.extending(&"RLChartEntry"):
		var kind: RLChartEntry = script.new()
		if kind.is_available(_context):
			kinds.append(script)
			popup.add_item(kind.menu_label())
	popup.add_separator()
	popup.add_item(RESET_LABEL)


## The labels of the menu's items, in order (the separator as an empty one).
func item_labels() -> PackedStringArray:
	var popup := get_popup()
	var found := PackedStringArray()
	for i in popup.item_count:
		found.append(popup.get_item_text(i))
	return found


## Chooses the item labelled `label`, as a click on it does.
func choose(label: String) -> void:
	var index := item_labels().find(label)
	if index >= 0:
		get_popup().index_pressed.emit(index)


func _on_index_pressed(index: int) -> void:
	if index < kinds.size():
		kind_chosen.emit(kinds[index])
	elif get_popup().get_item_text(index) == RESET_LABEL:
		reset_chosen.emit()


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		var has_icon := RLTheme.has_icon(self, ICON)
		icon = RLTheme.icon(self, ICON) if has_icon else null
		text = TEXT if has_icon else FALLBACK_TEXT
