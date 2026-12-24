@tool
extends MenuButton
## A chart card's ⋯ menu at the end of its title bar: the items the card offers, of Item (a chart of the project's layout:
## Edit…, Move to group ▸ with every other metric group, Remove; a built-in chart: Hide). Choosing one emits chosen(), or
## moved() with the group. The editor's menu icon, a ⋯ where the theme has none. Preloaded, no class_name.

const RunText := preload("res://addons/godot_rl/editor/runs/run_text.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

enum RLItem { EDIT, MOVE, REMOVE, HIDE }

signal chosen(item: RLItem)
signal moved(group: RLMetric.RLMetricGroup)

const LABELS := {RLItem.EDIT: "Edit…", RLItem.MOVE: "Move to group", RLItem.REMOVE: "Remove", RLItem.HIDE: "Hide"}
const ICON := &"GuiTabMenuHl"
const FALLBACK_TEXT := "⋯"
const TOOLTIP := "Chart options"

## The groups under Move to group, or null without that item.
var move_menu: PopupMenu


## A menu of `items`; Move to group leaves out `group`, the one the chart is in.
func _init(items: Array[RLItem], group := RLMetric.RLMetricGroup.GAME) -> void:
	flat = true
	tooltip_text = TOOLTIP
	var popup := get_popup()
	for item in items:
		if item == RLItem.MOVE:
			move_menu = _groups_but(group)
			popup.add_submenu_node_item(LABELS[item], move_menu, item)
		else:
			popup.add_item(LABELS[item], item)
	popup.id_pressed.connect(func(id: int) -> void: chosen.emit(id as RLItem))


## The labels of the menu's items, in order.
func item_labels() -> PackedStringArray:
	var popup := get_popup()
	var found := PackedStringArray()
	for i in popup.item_count:
		found.append(popup.get_item_text(i))
	return found


func _groups_but(current: RLMetric.RLMetricGroup) -> PopupMenu:
	var groups := PopupMenu.new()
	for group: RLMetric.RLMetricGroup in RLMetric.RLMetricGroup.values():
		if group != current:
			groups.add_item(RunText.group_label(group), group)
	groups.id_pressed.connect(func(id: int) -> void: moved.emit(id as RLMetric.RLMetricGroup))
	return groups


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		icon = RLTheme.icon_or_null(self, ICON)
		text = "" if icon != null else FALLBACK_TEXT
