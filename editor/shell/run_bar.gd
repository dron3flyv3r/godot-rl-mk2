@tool
extends HBoxContainer
## The run bar beside Godot's run buttons: the launcher's state, the Train menu (every RLLauncherEntry by group and
## order, each enabled or not when the menu opens), and Train and Stop buttons. Train runs the first entry. No entry is
## listed here: they are found when the bar is made. Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const ViewCatalog := preload("res://addons/godot_rl/editor/shell/view_catalog.gd")
const LauncherStatus := preload("res://addons/godot_rl/editor/common/launcher_status.gd")

var context: RLEditorContext
var entries: Array[RLLauncherEntry] = []
var status := Button.new()
var menu := MenuButton.new()
var train := Button.new()
var stop := Button.new()


func _init(context_: RLEditorContext) -> void:
	context = context_
	name = &"GodotRLRunBar"
	for view in ViewCatalog.create(RLLauncherEntry, context):
		entries.append(view)
	entries.sort_custom(func(a: RLLauncherEntry, b: RLLauncherEntry) -> bool:
		return a.group() < b.group() or (a.group() == b.group() and a.order() < b.order()))
	status.flat = true
	status.pressed.connect(context.show_screen)
	add_child(status)
	menu.text = "Train"
	menu.flat = true
	menu.about_to_popup.connect(_fill_menu)
	menu.get_popup().id_pressed.connect(_on_entry_chosen)
	add_child(menu)
	train.flat = true
	train.tooltip_text = entries[0].title() if not entries.is_empty() else ""
	train.disabled = entries.is_empty()
	train.pressed.connect(func() -> void: _on_entry_chosen(0))
	add_child(train)
	stop.flat = true
	stop.tooltip_text = "Stop"
	stop.pressed.connect(func() -> void: context.hub.stop())
	add_child(stop)
	context.hub.launch_changed.connect(_update_state)
	_update_state()


## The menu's items now: one per entry, enabled when it can run, a separator between groups.
func _fill_menu() -> void:
	var popup := menu.get_popup()
	popup.clear()
	for i in entries.size():
		if i > 0 and entries[i].group() != entries[i - 1].group():
			popup.add_separator()
		var detail := entries[i].detail(context)
		popup.add_item(entries[i].title() if detail.is_empty() else "%s    %s" % [entries[i].title(), detail], i)
		popup.set_item_disabled(popup.get_item_index(i), not entries[i].is_enabled(context))
		if not entries[i].icon_name().is_empty():
			popup.set_item_icon(popup.get_item_index(i), RLTheme.icon(self, entries[i].icon_name()))


func _on_entry_chosen(index: int) -> void:
	if index >= 0 and index < entries.size() and entries[index].is_enabled(context):
		entries[index].activate(context)


func _update_state() -> void:
	var launcher := context.hub.launcher
	status.text = LauncherStatus.LauncherState.keys()[launcher.state].capitalize()
	stop.disabled = not launcher.is_busy()


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		train.icon = RLTheme.icon(self, &"Play")
		stop.icon = RLTheme.icon(self, &"Stop")
