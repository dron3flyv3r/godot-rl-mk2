@tool
extends GridContainer
## Captions and their values in two columns ("Steps  152,000 / 150,000"), as in the run details and the Models
## screen. set_value() adds a row the first time a caption is given and later changes only that row's text, so a view
## can call it on every update without making nodes. Captions are dim, values plain; a value can be marked as a
## warning. A value too wide for its column ends in an ellipsis; its tooltip always holds the whole value. Preloaded, no
## class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

## caption -> [caption Label, value Label]
var _rows := {}


func _init() -> void:
	columns = 2


## Shows `value` beside `caption`; on hover the whole value shows, then `tooltip` explaining it.
func set_value(caption: String, value: String, tooltip := "") -> void:
	var row: Array = _rows.get(caption, [])
	if row.is_empty():
		row = [_label(caption, true), _label("", false)]
		_rows[caption] = row
		add_child(row[0])
		add_child(row[1])
	var label: Label = row[1]
	if label.text != value:
		label.text = value
	label.tooltip_text = _tooltip_of(value, tooltip)


## Shows `text` beside `caption` as a link (a LinkButton, returned so the caller connects its press once); the row is
## made the first time and later only its text changes.
func set_link(caption: String, text: String, tooltip := "") -> LinkButton:
	var row: Array = _rows.get(caption, [])
	if row.is_empty():
		var link := LinkButton.new()
		link.underline = LinkButton.UNDERLINE_MODE_ON_HOVER
		link.size_flags_horizontal = Control.SIZE_SHRINK_BEGIN
		row = [_label(caption, true), link]
		_rows[caption] = row
		add_child(row[0])
		add_child(link)
	var button := row[1] as LinkButton
	if button == null:
		return null
	if button.text != text:
		button.text = text
	button.tooltip_text = _tooltip_of(text, tooltip)
	return button


## Marks a value as a warning (the editor's warning colour) or not.
func set_warning(caption: String, warning: bool) -> void:
	var row: Array = _rows.get(caption, [])
	if row.is_empty():
		return
	var label: Label = row[1]
	if warning:
		label.add_theme_color_override(&"font_color", RLTheme.warning(self))
	else:
		label.remove_theme_color_override(&"font_color")


func value_of(caption: String) -> String:
	var row: Array = _rows.get(caption, [])
	return row[1].text if not row.is_empty() else ""


func has_row(caption: String) -> bool:
	return _rows.has(caption)


## The rows' captions, top to bottom.
func captions() -> PackedStringArray:
	var shown := PackedStringArray()
	for i in range(0, get_child_count(), columns):
		shown.append((get_child(i) as Label).text)
	return shown


func row_count() -> int:
	return _rows.size()


## Puts the rows of `order` first, in that order; a row without a value is skipped and other rows follow. `order` holds
## the caller's own typed row keys (an enum) and `caption_of` maps each key to the caption its row was given.
func arrange(order: Array, caption_of: Dictionary) -> void:
	_put_first(PackedStringArray(order.map(func(key: Variant) -> String: return caption_of.get(key, ""))))


## Shows only the rows of `captions`, in that order: the others are removed. For rows that come from data (a layer's
## settings), where arrange() takes the caller's typed keys.
func keep_only(captions: PackedStringArray) -> void:
	for caption in self.captions():
		if not captions.has(caption):
			remove_row(caption)
	_put_first(captions)


func remove_row(caption: String) -> void:
	var row: Array = _rows.get(caption, [])
	for label: Control in row:
		remove_child(label)
		label.queue_free()
	_rows.erase(caption)


func clear_rows() -> void:
	for caption in _rows.keys():
		remove_row(caption)


## Puts the rows of `captions` first, in that order; a caption without a row is skipped.
func _put_first(captions: PackedStringArray) -> void:
	var index := 0
	for caption in captions:
		var row: Array = _rows.get(caption, [])
		if row.is_empty():
			continue
		move_child(row[0], index)
		move_child(row[1], index + 1)
		index += 2


static func _tooltip_of(value: String, tooltip: String) -> String:
	if tooltip.is_empty() or tooltip == value:
		return value
	return tooltip if tooltip.begins_with(value) else "%s\n%s" % [value, tooltip]


func _label(text: String, caption: bool) -> Label:
	var label := Label.new()
	label.text = text
	if caption:
		_style_caption(label)
	else:
		label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		label.mouse_filter = Control.MOUSE_FILTER_PASS
	return label


func _style_caption(label: Label) -> void:
	if is_inside_tree():
		label.add_theme_color_override(&"font_color", RLTheme.dim_text(self))


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		for row in _rows.values():
			_style_caption(row[0])
