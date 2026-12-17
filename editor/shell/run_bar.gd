@tool
extends HBoxContainer
## The run bar in the editor's top bar: the status chip of the launcher's state (it opens the GodotRL screen), the Train
## menu (every RLLauncherEntry by group and order, each enabled or not when the menu opens), and Train and Stop buttons.
## Train runs the entry that says it is the default (RLLauncherEntry.is_default); it is off, its tooltip saying why, while
## a game runs or no scene is open. A scene check's findings open in a dialog; a launch that could not start or run says
## so in a message of its own. No entry is listed here: they are found when the bar is made. Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const ViewCatalog := preload("res://addons/godot_rl/editor/shell/view_catalog.gd")
const RunStatusChip := preload("res://addons/godot_rl/editor/launcher/run_status_chip.gd")
const CheckResultDialog := preload("res://addons/godot_rl/editor/launcher/check/check_result_dialog.gd")
const LaunchProblemDialog := preload("res://addons/godot_rl/editor/launcher/launch_problem_dialog.gd")

const NO_TRAIN_ENTRY := "No entry of the Train menu trains."

var context: RLEditorContext
var entries: Array[RLLauncherEntry] = []
var status: RunStatusChip
var check_dialog: CheckResultDialog
var problem_dialog: LaunchProblemDialog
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
	check_dialog.train_requested.connect(run_default)
	add_child(check_dialog)
	problem_dialog = LaunchProblemDialog.new()
	add_child(problem_dialog)
	context.hub.message_received.connect(_on_message)
	context.hub.launch_failed.connect(problem_dialog.show_reason)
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
	context.scene_to_train_changed.connect(_update_state)
	_update_state()


## The entry the Train button runs: the first entry that says it is the default, or null when none does.
func default_entry() -> RLLauncherEntry:
	for entry in entries:
		if entry.is_default():
			return entry
	return null


## Runs the default entry (the Train button, and "Train anyway" of the check dialog) when it can run.
func run_default() -> void:
	var entry := default_entry()
	if entry == null:
		problem_dialog.show_reason(NO_TRAIN_ENTRY)
	elif entry.is_enabled(context):
		entry.activate(context)
	else:
		problem_dialog.show_reason(entry.disabled_reason(context))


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
		var enabled := entries[i].is_enabled(context)
		popup.set_item_disabled(popup.get_item_index(i), not enabled)
		popup.set_item_tooltip(popup.get_item_index(i), detail if enabled else entries[i].disabled_reason(context))
		if not entries[i].icon_name().is_empty():
			popup.set_item_icon(popup.get_item_index(i), RLTheme.icon(self, entries[i].icon_name()))


func _on_entry_chosen(index: int) -> void:
	if index >= 0 and index < entries.size() and entries[index].is_enabled(context):
		entries[index].activate(context)


func _update_state() -> void:
	stop.disabled = not context.hub.launcher.is_busy()
	var entry := default_entry()
	train.disabled = entry == null or not entry.is_enabled(context)
	train.tooltip_text = NO_TRAIN_ENTRY if entry == null else (entry.disabled_reason(context) if train.disabled else entry.title())


func _on_message(message: RLDebugMessage) -> void:
	if not message is RLSceneCheckReport:
		return
	if context.hub.launcher.is_launch_failure(message):
		problem_dialog.show_report(message)
	else:
		check_dialog.show_report(message)


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		train.icon = RLTheme.icon(self, &"Play")
		menu.icon = RLTheme.icon(self, &"GuiDropdown")
		stop.icon = RLTheme.icon(self, &"Stop")
