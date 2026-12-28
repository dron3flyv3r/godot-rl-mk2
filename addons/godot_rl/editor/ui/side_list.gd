@tool
extends VBoxContainer
## A list at the side of a page (the Runs page's runs, the Models page's models): a filter field, group headers and
## rows (SideListRow records: an optional colour square, the text, a dim detail, a tooltip). Clicking a row selects it;
## clicking its colour square toggles it. A button collapses the list to a rail one square wide, where a row shows only
## its square (its text becomes the tooltip; a row without a colour shows a dim outlined square there, which selects
## the row) and groups are thin separators; show_all_toggle() puts one square for all rows beside the filter; the filter and the selection are kept for
## when it opens again. remember_collapsed() keeps whether it is collapsed for this user of the project (or the owner
## keeps it: collapsed_changed, set_collapsed()). The rows are made in set_groups() and only their text and state change in refresh_rows().
## Preloaded, no class_name.

const RLSideListRow := preload("res://addons/godot_rl/editor/ui/side_list_row.gd")
const RLSideListGroup := preload("res://addons/godot_rl/editor/ui/side_list_group.gd")
const RLSideListButton := preload("res://addons/godot_rl/editor/ui/side_list_button.gd")
const RLSectionHeader := preload("res://addons/godot_rl/editor/ui/section_header.gd")
const RLIconButton := preload("res://addons/godot_rl/editor/ui/icon_button.gd")
const ColorSwatch := preload("res://addons/godot_rl/editor/ui/color_swatch.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

## A row was clicked (it is now the selected row).
signal row_selected(row: RLSideListRow)
## A row's colour square was clicked: `row.toggled` holds its new state.
signal row_toggled(row: RLSideListRow)
## The square for all rows was clicked: the owner toggles the rows and shows the square anew.
signal all_toggled(on: bool)
## The collapse button was pressed.
signal collapsed_changed(collapsed: bool)
## The list's theme changed and is in effect (Control.theme_changed comes before it is): owners whose rows take colours
## from the theme give them again here.
signal theme_applied()

## The open list's width in font sizes: a run's name and its detail fit a row.
const OPEN_WIDTH_EM := 20
const COLLAPSE_ICON := &"Back"
const EXPAND_ICON := &"Forward"
## The button's text where the editor has no icons (a headless test).
const COLLAPSE_TEXT := "«"
const EXPAND_TEXT := "»"
## A rail row's tooltip: its text and its detail.
const RAIL_TOOLTIP := "%s · %s"

## Toggles every row; only where the owner asked for it, and not in the rail.
var all_swatch := ColorSwatch.new()
var filter := LineEdit.new()
var collapse_button := RLIconButton.new()
## Dim text under the rows ("4 runs · 3 in the charts", set_footer()), whole in its tooltip; hidden while empty and in
## the rail.
var footer := Label.new()
var collapse_tooltip := "Collapse the list"
var expand_tooltip := "Open the list"
var groups: Array[RLSideListGroup] = []
## Every row, in list order, and the control showing each.
var rows: Array[RLSideListRow] = []
var controls: Array[RLSideListButton] = []
var headers: Array[RLSectionHeader] = []

var _collapsed := false
var _has_all_toggle := false
var _selected: RLSideListRow
var _column := VBoxContainer.new()
var _button_group := ButtonGroup.new()
var _separators: Array[HSeparator] = []
## Each header's rows' indices, by group index.
var _group_rows: Array[PackedInt32Array] = []


func _init() -> void:
	var top := HBoxContainer.new()
	all_swatch.toggled.connect(all_toggled.emit)
	top.add_child(all_swatch)
	filter.clear_button_enabled = true
	filter.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	filter.text_changed.connect(func(_text: String) -> void: _apply_filter())
	top.add_child(filter)
	collapse_button.pressed.connect(func() -> void:
		set_collapsed(not _collapsed)
		collapsed_changed.emit(_collapsed))
	top.add_child(collapse_button)
	add_child(top)
	var scroll := ScrollContainer.new()
	scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_column.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	scroll.add_child(_column)
	add_child(scroll)
	footer.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	footer.mouse_filter = Control.MOUSE_FILTER_PASS
	add_child(footer)
	_apply_state()


## Makes the rows again for `groups_`; the selected row is kept when its item is still listed.
func set_groups(groups_: Array[RLSideListGroup]) -> void:
	var selected_item: Variant = _selected.item if _selected != null else null
	for child in _column.get_children():
		_column.remove_child(child)
		child.queue_free()
	groups = groups_
	rows.clear()
	controls.clear()
	headers.clear()
	_separators.clear()
	_group_rows.clear()
	_selected = null
	for group in groups:
		_add_group(group)
	if selected_item != null:
		select_item(selected_item)
	_apply_state()


## Shows every row's record as it is now (text, detail, colour square, tooltip).
func refresh_rows() -> void:
	for i in rows.size():
		_show_row(i)


## Selects the row of `item` without telling anyone (the owner chose it); nothing selected when no row has it.
func select_item(item: Variant) -> void:
	_selected = row_of_item(item) if item != null else null
	for i in rows.size():
		controls[i].set_pressed_no_signal(rows[i] == _selected)


## Sets the dim text under the rows; empty hides it.
func set_footer(text: String) -> void:
	if footer.text != text:
		footer.text = text
		footer.tooltip_text = text
	footer.visible = not _collapsed and not text.is_empty()


## Puts the square that toggles every row beside the filter: filled when `on`, half of it when only some rows are.
func show_all_toggle(on: bool, is_partial: bool, tooltip: String) -> void:
	_has_all_toggle = true
	all_swatch.shown = on
	all_swatch.is_partial = is_partial
	all_swatch.tooltip_text = tooltip
	all_swatch.visible = not _collapsed


func hide_all_toggle() -> void:
	_has_all_toggle = false
	all_swatch.visible = false


func selected_row() -> RLSideListRow:
	return _selected


func row_of_item(item: Variant) -> RLSideListRow:
	for row in rows:
		if is_same(row.item, item):
			return row
	return null


func control_of(row: RLSideListRow) -> RLSideListButton:
	var index := rows.find(row)
	return controls[index] if index >= 0 else null


func is_collapsed() -> bool:
	return _collapsed


## Collapses the list as this user of the project left it (the project state `key` of `editor`) and keeps it there from
## now on.
func remember_collapsed(editor: RLEditorPort, key: RLUiStateKey) -> void:
	set_collapsed(editor.project_state(key))
	collapsed_changed.connect(func(collapsed: bool) -> void: editor.set_project_state(key, collapsed))


## Opens the list (false) or collapses it to the rail (true); the collapse button does this and says so.
func set_collapsed(collapsed: bool) -> void:
	_collapsed = collapsed
	_apply_state()


func _add_group(group: RLSideListGroup) -> void:
	var separator := HSeparator.new()
	_column.add_child(separator)
	_separators.append(separator)
	var header := RLSectionHeader.new(group.title)
	header.hint = group.hint
	_column.add_child(header)
	headers.append(header)
	var indices := PackedInt32Array()
	for row in group.rows:
		indices.append(rows.size())
		_add_row(row)
	_group_rows.append(indices)


func _add_row(row: RLSideListRow) -> void:
	var control := RLSideListButton.new()
	control.button_group = _button_group
	control.toggled.connect(func(on: bool) -> void:
		if on:
			_selected = row
			row_selected.emit(row))
	control.shown_changed.connect(func(on: bool) -> void:
		if not row.swatch_toggles:
			control.set_shown(row.toggled)
			return
		row.toggled = on
		row_toggled.emit(row))
	_column.add_child(control)
	rows.append(row)
	controls.append(control)
	_show_row(rows.size() - 1)


func _show_row(index: int) -> void:
	var row := rows[index]
	var control := controls[index]
	control.set_row(row.text, row.swatch if row.has_swatch else RLTheme.dim_text(self), row.detail)
	control.set_shown(row.toggled and row.has_swatch)
	control.swatch.visible = row.has_swatch or _collapsed
	control.swatch.mouse_filter = Control.MOUSE_FILTER_STOP if row.has_swatch and row.swatch_toggles else Control.MOUSE_FILTER_IGNORE
	control.name_label.visible = not _collapsed
	control.detail_label.visible = not _collapsed and not row.detail.is_empty()
	control.tooltip_text = _rail_tooltip(row) if _collapsed else _open_tooltip(row)


## An open row's tooltip: the row's own tooltip, then its text and detail whole (a narrow row elides them).
func _open_tooltip(row: RLSideListRow) -> String:
	return _rail_tooltip(row) if row.tooltip.is_empty() else "%s\n%s" % [row.tooltip, _rail_tooltip(row)]


func _rail_tooltip(row: RLSideListRow) -> String:
	return RAIL_TOOLTIP % [row.text, row.detail] if not row.detail.is_empty() else row.text


## Shows the open list or the rail: the filter, headers and footer only open, the filter applied only open.
func _apply_state() -> void:
	filter.visible = not _collapsed
	all_swatch.visible = _has_all_toggle and not _collapsed
	footer.visible = not _collapsed and not footer.text.is_empty()
	collapse_button.tooltip_text = expand_tooltip if _collapsed else collapse_tooltip
	collapse_button.icon_name = EXPAND_ICON if _collapsed else COLLAPSE_ICON
	collapse_button.fallback_text = EXPAND_TEXT if _collapsed else COLLAPSE_TEXT
	_fit_width()
	refresh_rows()
	_apply_filter()


func _apply_filter() -> void:
	var needle := filter.text.strip_edges().to_lower() if not _collapsed else ""
	for g in groups.size():
		var whole_group := needle.is_empty() or groups[g].matches(needle)
		var any := false
		for index in _group_rows[g]:
			controls[index].visible = whole_group or rows[index].matches(needle)
			any = any or controls[index].visible
		headers[g].visible = any and not _collapsed
		_separators[g].visible = any and _collapsed


func _fit_width() -> void:
	var width := 0.0 if _collapsed or not is_inside_tree() else float(RLTheme.font_size(self) * OPEN_WIDTH_EM)
	if custom_minimum_size.x != width:
		custom_minimum_size.x = width


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		footer.add_theme_color_override(&"font_color", RLTheme.dim_text(self))
		all_swatch.color = RLTheme.dim_text(self)
		_fit_width()
		refresh_rows()
		theme_applied.emit()
