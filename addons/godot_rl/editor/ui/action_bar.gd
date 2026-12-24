@tool
extends HBoxContainer
## A row of actions for one subject (a run, a model, a row of a run's Models card): a button for every action that is
## not in_menu(), in the order given, each only while it is_shown() (a hidden one leaves no gap), with its title_for(),
## icon_for(), tooltip() and enabled state for the subject; and a "⋯" menu with the others, filled when it opens (none
## when no action is in the menu). show() hands the bar its subject; refresh() asks the actions again (the game started,
## the run paused). An action's files_changed tells the context (RLEditorContext.files_changed), so every page reads
## again. Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const MoreMenu := preload("res://addons/godot_rl/editor/ui/more_menu.gd")


## One action of the bar and where it shows: its button, or its id in the menu.
class RLActionButton:
	var action: RLAction
	## The button; null for an action in the menu.
	var button: Button
	## The action's id in the menu; -1 for a button.
	var menu_id := -1


var entries: Array[RLActionButton] = []
## The "⋯" menu; null when no action is in it.
var menu: MenuButton

var _context: RLEditorContext
var _subject: Variant = null


func _init(context: RLEditorContext, actions: Array[RLAction]) -> void:
	_context = context
	for action in actions:
		if not action.files_changed.is_connected(context.notify_files_changed):
			action.files_changed.connect(context.notify_files_changed)
		var entry := RLActionButton.new()
		entry.action = action
		if action.in_menu():
			entry.menu_id = entries.size()
		else:
			entry.button = Button.new()
			entry.button.text = action.title()
			entry.button.size_flags_vertical = Control.SIZE_SHRINK_CENTER
			entry.button.pressed.connect(_activate.bind(action))
			add_child(entry.button)
		entries.append(entry)
	if entries.any(func(entry: RLActionButton) -> bool: return entry.button == null):
		menu = MoreMenu.new()
		menu.size_flags_vertical = Control.SIZE_SHRINK_CENTER
		menu.about_to_popup.connect(_fill_menu)
		menu.get_popup().id_pressed.connect(func(id: int) -> void: _activate(entries[id].action))
		add_child(menu)
	show_subject(null)


## The actions act on `subject` now (null: none: no button shows, the menu is disabled).
func show_subject(subject: Variant) -> void:
	_subject = subject
	refresh()


## Asks every action again whether it is shown and enabled for the subject.
func refresh() -> void:
	for entry in entries:
		if entry.button == null:
			continue
		var button := entry.button
		button.visible = _subject != null and entry.action.is_shown(_context, _subject)
		if not button.visible:
			continue
		button.text = entry.action.title_for(_context, _subject)
		button.disabled = not entry.action.is_enabled(_context, _subject)
		button.tooltip_text = entry.action.tooltip(_context, _subject)
		_set_icon(button, entry.action.icon_for(_context, _subject))
	if menu != null:
		menu.disabled = _subject == null


## The button of the action of script `script`; null when it has none (none such, or it is in the menu).
func button_of(script: Script) -> Button:
	var entry := _entry_of(script)
	return entry.button if entry != null else null


## The menu id of the action of script `script`; -1 when it is not in the menu.
func menu_id_of(script: Script) -> int:
	var entry := _entry_of(script)
	return entry.menu_id if entry != null else -1


## The texts of the buttons shown now, left to right.
func shown_button_titles() -> PackedStringArray:
	var titles := PackedStringArray()
	for entry in entries:
		if entry.button != null and entry.button.visible:
			titles.append(entry.button.text)
	return titles


## The menu's entries for the subject now, in order.
func menu_titles() -> PackedStringArray:
	var titles := PackedStringArray()
	if menu == null:
		return titles
	_fill_menu()
	var popup := menu.get_popup()
	for i in popup.item_count:
		titles.append(popup.get_item_text(i))
	return titles


func _entry_of(script: Script) -> RLActionButton:
	for entry in entries:
		if entry.action.get_script() == script:
			return entry
	return null


func _fill_menu() -> void:
	var popup := menu.get_popup()
	popup.clear()
	if _subject == null:
		return
	for entry in entries:
		if entry.button != null or not entry.action.is_shown(_context, _subject):
			continue
		popup.add_item(entry.action.title_for(_context, _subject), entry.menu_id)
		var index := popup.get_item_index(entry.menu_id)
		popup.set_item_disabled(index, not entry.action.is_enabled(_context, _subject))
		popup.set_item_tooltip(index, entry.action.tooltip(_context, _subject))


func _activate(action: RLAction) -> void:
	if _subject != null and action.is_enabled(_context, _subject):
		action.activate(_context, _subject)


func _set_icon(button: Button, icon_name: StringName) -> void:
	var next: Texture2D = RLTheme.icon_or_null(button, icon_name) if button.is_inside_tree() else null
	if button.icon != next:
		button.icon = next


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		refresh()
