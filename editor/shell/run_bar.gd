@tool
extends HBoxContainer
## The run bar in the editor's top bar: the status chip of the launcher's state (it opens the GodotRL screen), the Train
## menu (every RLLauncherEntry by group and order, each enabled or not when the menu opens), and Train and Stop buttons.
## Train runs the first entry. A scene check's findings open in a dialog. No entry is listed here: they are found when
## the bar is made. Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const ViewCatalog := preload("res://addons/godot_rl/editor/shell/view_catalog.gd")
const RunStatusChip := preload("res://addons/godot_rl/editor/launcher/run_status_chip.gd")
const CheckResultDialog := preload("res://addons/godot_rl/editor/launcher/check/check_result_dialog.gd")

var context: RLEditorContext
var entries: Array[RLLauncherEntry] = []
var status: RunStatusChip
var check_dialog: CheckResultDialog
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
	status = RunStatusChip.new(context)
	add_child(status)
	check_dialog = CheckResultDialog.new(context)
	check_dialog.train_requested.connect(_on_entry_chosen.bind(0))
	add_child(check_dialog)
	context.hub.message_received.connect(_on_message)
	menu.text = "Train"
	menu.icon_alignment = HORIZONTAL_ALIGNMENT_RIGHT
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
	context.runs.refresh()
	var popup := menu.get_popup()
	popup.clear()
	for i in entries.size():
		if i > 0 and entries[i].group() != entries[i - 1].group():
			popup.add_separator()
		var detail := entries[i].detail(context)
		popup.add_item(entries[i].title() if detail.is_empty() else "%s    %s" % [entries[i].title(), detail], i)
		popup.set_item_disabled(popup.get_item_index(i), not entries[i].is_enabled(context))
		popup.set_item_tooltip(popup.get_item_index(i), detail)
		if not entries[i].icon_name().is_empty():
			popup.set_item_icon(popup.get_item_index(i), RLTheme.icon(self, entries[i].icon_name()))


func _on_entry_chosen(index: int) -> void:
	if index >= 0 and index < entries.size() and entries[index].is_enabled(context):
		entries[index].activate(context)


func _update_state() -> void:
	stop.disabled = not context.hub.launcher.is_busy()


func _on_message(message: RLDebugMessage) -> void:
	if message is RLSceneCheckReport:
		check_dialog.show_report(message)


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		train.icon = RLTheme.icon(self, &"Play")
		menu.icon = RLTheme.icon(self, &"GuiDropdown")
		stop.icon = RLTheme.icon(self, &"Stop")
