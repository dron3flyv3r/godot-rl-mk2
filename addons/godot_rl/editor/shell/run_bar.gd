@tool
extends HBoxContainer
## The run bar in the editor's top bar: the status chip of the launcher's state (it opens the GodotRL screen), the Train
## menu (every RLLauncherEntry by group and order, each enabled or not when the menu opens), and Train and Stop buttons.
## Train runs the entry that says it is the default (RLLauncherEntry.is_default); it is off, its tooltip saying why, while
## a game runs or no scene is open. A scene check's findings open in a dialog; a launch that could not start or run says
## so in a message of its own. No entry is listed here: they are found when the bar is made. Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const LauncherEntries := preload("res://addons/godot_rl/editor/shell/launcher_entries.gd")
const RLRunStatusChip := preload("res://addons/godot_rl/editor/launcher/run_status_chip.gd")
const RLCheckResultDialog := preload("res://addons/godot_rl/editor/launcher/check/check_result_dialog.gd")
const RLLaunchProblemDialog := preload("res://addons/godot_rl/editor/launcher/launch_problem_dialog.gd")

const NO_TRAIN_ENTRY := "No entry of the Train menu trains."

var context: RLEditorContext
var entries: Array[RLLauncherEntry] = []
var status: RLRunStatusChip
var check_dialog: RLCheckResultDialog
var problem_dialog: RLLaunchProblemDialog
var menu := MenuButton.new()
var train := Button.new()
var stop := Button.new()

var _submenus: Array[PopupMenu] = []
## The launch problem on now has opened its dialog.
var _told := false


func _init(context_: RLEditorContext) -> void:
	context = context_
	name = &"GodotRLRunBar"
	entries = LauncherEntries.all(context)
	status = RLRunStatusChip.new(context)
	add_child(status)
	check_dialog = RLCheckResultDialog.new(context)
	check_dialog.train_requested.connect(run_default)
	add_child(check_dialog)
	problem_dialog = RLLaunchProblemDialog.new()
	add_child(problem_dialog)
	context.hub.message_received.connect(_on_message)
	context.hub.launch_failed.connect(problem_dialog.show_reason)
	context.hub.process_ended.connect(_on_process_ended)
	status.problem_opened.connect(show_problem)
	menu.text = "Train"
	menu.icon_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	menu.about_to_popup.connect(_fill_menu)
	menu.get_popup().id_pressed.connect(_on_entry_chosen)
	add_child(menu)
	train.flat = true
	train.pressed.connect(run_default)
	add_child(train)
	stop.flat = true
	stop.tooltip_text = "Stop"
	stop.pressed.connect(func() -> void: context.hub.stop())
	add_child(stop)
	context.hub.launch_changed.connect(_update_state)
	context.hub.launch_changed.connect(_tell_of_problem)
	context.scene_to_train_changed.connect(_update_state)
	_update_state()


## The entry the Train button runs: the first entry that says it is the default, or null when none does.
func default_entry() -> RLLauncherEntry:
	return LauncherEntries.default_among(entries)


## Runs the default entry (the Train button, and "Train anyway" of the check dialog) when it can run.
func run_default() -> void:
	var entry := default_entry()
	if entry == null:
		problem_dialog.show_reason(NO_TRAIN_ENTRY)
	elif entry.is_enabled(context):
		entry.activate(context)
	else:
		problem_dialog.show_reason(entry.disabled_reason(context))


## The menu's items now: one per listed entry, enabled when it can run, a separator between groups; an entry with choices
## (RLSubmenuLauncherEntry) opens a submenu of radio and check items.
func _fill_menu() -> void:
	context.runs.refresh()
	var popup := menu.get_popup()
	popup.clear()
	for submenu in _submenus:
		popup.remove_child(submenu)
		submenu.queue_free()
	_submenus.clear()
	var previous: RLLauncherEntry = null
	for i in entries.size():
		if not _is_listed(entries[i]):
			continue
		if previous != null and entries[i].group() != previous.group():
			popup.add_separator()
		previous = entries[i]
		var detail := entries[i].detail(context)
		var text := entries[i].title() if detail.is_empty() else "%s    %s" % [entries[i].title(), detail]
		if entries[i] is RLSubmenuLauncherEntry:
			_add_submenu(popup, entries[i], i, text)
		else:
			popup.add_item(text, i)
		var item := popup.get_item_index(i)
		var enabled := entries[i].is_enabled(context)
		popup.set_item_disabled(item, not enabled)
		popup.set_item_tooltip(item, detail if enabled else entries[i].disabled_reason(context))
		if not entries[i].icon_name().is_empty():
			popup.set_item_icon(item, RLTheme.icon(self, entries[i].icon_name()))


func _is_listed(entry: RLLauncherEntry) -> bool:
	return not entry is RLSubmenuLauncherEntry or (entry as RLSubmenuLauncherEntry).is_listed(context)


func _add_submenu(popup: PopupMenu, entry: RLSubmenuLauncherEntry, id: int, text: String) -> void:
	var submenu := PopupMenu.new()
	submenu.name = &"GodotRLSubmenu%d" % id
	popup.add_child(submenu)
	_submenus.append(submenu)
	var choices := entry.choices(context)
	for i in choices.size():
		var choice := choices[i]
		if choice.separator_before:
			submenu.add_separator()
		var label := choice.label if choice.detail.is_empty() else "%s    %s" % [choice.label, choice.detail]
		if choice.is_flag:
			submenu.add_check_item(label, i)
			submenu.set_item_checked(submenu.get_item_index(i), choice.selected)
		else:
			submenu.add_radio_check_item(label, i)
			submenu.set_item_checked(submenu.get_item_index(i), choice.selected)
	submenu.id_pressed.connect(func(index: int) -> void: entry.choose(context, index))
	popup.add_submenu_node_item(text, submenu, id)


func _on_entry_chosen(index: int) -> void:
	if index >= 0 and index < entries.size() and entries[index].is_enabled(context):
		entries[index].activate(context)


func _update_state() -> void:
	stop.disabled = not context.hub.launcher.is_busy()
	var entry := default_entry()
	train.disabled = entry == null or not entry.is_enabled(context)
	train.tooltip_text = NO_TRAIN_ENTRY if entry == null else (entry.disabled_reason(context) if train.disabled else entry.title())


## Opens the dialog about the launch's problem.
func show_problem() -> void:
	var launcher := context.hub.launcher
	if not launcher.is_launch_problem():
		return
	if launcher.check != null:
		problem_dialog.show_report(launcher.check, context.hub.output())
	else:
		problem_dialog.show_problem(launcher, context.hub.output())


## A new problem opens its dialog by itself, once this poll has read the output that came with it.
func _tell_of_problem() -> void:
	var is_news := context.hub.launcher.is_news()
	if is_news and not _told:
		show_problem.call_deferred()
	_told = is_news


## The process printed its last lines: an open dialog shows them too.
func _on_process_ended() -> void:
	if problem_dialog.visible:
		show_problem()


func _on_message(message: RLDebugMessage) -> void:
	if not message is RLSceneCheckReport:
		return
	if context.hub.launcher.is_launch_failure(message):
		problem_dialog.show_report(message, context.hub.output())
	else:
		check_dialog.show_report(message)


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		train.icon = RLTheme.icon(self, &"Play")
		menu.icon = RLTheme.icon(self, &"GuiDropdown")
		stop.icon = RLTheme.icon(self, &"Stop")
