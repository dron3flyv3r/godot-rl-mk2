@tool
@abstract
extends Control
## Items drawn beside each other, of which one is chosen with the mouse, the arrow keys, Home or End. It is one control for any
## number of items and draws only those in view. A subclass lays the items out and draws one. Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

## The user chose an item. `more_may_follow`: with a key, which may be held down.
signal picked(index: int, more_may_follow: bool)

## Whether the items can be chosen.
var clickable := false:
	set(value):
		clickable = value
		focus_mode = Control.FOCUS_ALL if value else Control.FOCUS_NONE
		mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND if value else Control.CURSOR_ARROW
## -1 for none.
var chosen := -1:
	set(value):
		if chosen != value:
			chosen = value
			queue_redraw()

## Where each item is.
var _rects: Array[Rect2] = []
## How many items are in a line; the up and down keys move by it when there are more lines.
var _a_line := 1
var _hovered := -1
## The item to scroll to once the control has its place.
var _to_reveal := -1
## The part of the control that was in view when it was drawn.
var _drawn := Rect2()


func _init() -> void:
	mouse_filter = Control.MOUSE_FILTER_PASS


## Sets _rects and _a_line for `width`, and gives the size they need.
@abstract func _lay_out(width: float) -> Vector2


@abstract func _draw_item(index: int, rect: Rect2) -> void


## The whole text of an item, for its tooltip.
@abstract func item_text(index: int) -> String


func item_count() -> int:
	return _rects.size()


func item_rect(index: int) -> Rect2:
	return _rects[index]


## The item under a point, or -1.
func item_at(point: Vector2) -> int:
	for i in _rects.size():
		if _rects[i].has_point(point):
			return i
	return -1


func is_hovered(index: int) -> bool:
	return clickable and index == _hovered


## The items are others: they are laid out and drawn anew.
func _items_changed() -> void:
	_hovered = -1
	_lay_out(size.x)
	update_minimum_size()
	queue_redraw()


## Scrolls the item into view as soon as the control has its place, only sideways: a page does not move by itself.
func reveal_soon(index: int) -> void:
	_to_reveal = index


## Scrolls the item into view: in every scrolled place around it, or only in the ones that scroll sideways.
func reveal(index: int, only_sideways: bool) -> void:
	if index < 0 or index >= _rects.size():
		return
	var above := get_parent() as Control
	while above != null:
		var scroll := above as ScrollContainer
		if scroll != null:
			var rect := scroll.get_global_transform().affine_inverse() * (get_global_transform() * _rects[index])
			if scroll.horizontal_scroll_mode != ScrollContainer.SCROLL_MODE_DISABLED:
				scroll.scroll_horizontal += int(_way_into(rect.position.x, rect.end.x, scroll.size.x))
			if not only_sideways and scroll.vertical_scroll_mode != ScrollContainer.SCROLL_MODE_DISABLED:
				scroll.scroll_vertical += int(_way_into(rect.position.y, rect.end.y, scroll.size.y))
		above = above.get_parent() as Control


## How far a stretch must move back to be between 0 and `room`.
static func _way_into(from: float, to: float, room: float) -> float:
	return ceilf(maxf(minf(to - room, from), 0.0)) if to > room else floorf(minf(from, 0.0))


func _get_minimum_size() -> Vector2:
	return _lay_out(size.x)


func _get_tooltip(at: Vector2) -> String:
	var index := item_at(at)
	return item_text(index) if index >= 0 else ""


func _notification(what: int) -> void:
	match what:
		NOTIFICATION_THEME_CHANGED:
			_items_changed()
		NOTIFICATION_RESIZED:
			_lay_out(size.x)
			update_minimum_size()
			queue_redraw()
		NOTIFICATION_MOUSE_EXIT:
			_hover(-1)
		NOTIFICATION_FOCUS_ENTER, NOTIFICATION_FOCUS_EXIT:
			queue_redraw()


func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseMotion:
		_hover(item_at((event as InputEventMouseMotion).position))
	if not clickable:
		return
	var click := event as InputEventMouseButton
	if click != null and click.button_index == MOUSE_BUTTON_LEFT and click.pressed:
		var index := item_at(click.position)
		if index >= 0:
			grab_focus(true)
			_pick(index, false)
			accept_event()
	elif event is InputEventKey and event.is_pressed() and _move_with(event as InputEventKey):
		accept_event()


func _hover(index: int) -> void:
	if index != _hovered:
		_hovered = index
		queue_redraw()


func _pick(index: int, more_may_follow: bool) -> void:
	chosen = index
	picked.emit(index, more_may_follow)


func _move_with(event: InputEventKey) -> bool:
	var count := item_count()
	var moves := {&"ui_left": chosen - 1, &"ui_right": chosen + 1, &"ui_home": 0, &"ui_end": count - 1}
	if _a_line < count:
		moves.merge({&"ui_up": chosen - _a_line, &"ui_down": chosen + _a_line})
	for action: StringName in moves:
		if event.is_action(action, true):
			var next: int = moves[action]
			if next < 0 or next >= count:
				return false
			_pick(next, true)
			reveal(next, false)
			return true
	return false


## Items that came into view since the last drawing are drawn now.
func _process(_delta: float) -> void:
	if _to_reveal >= 0 and is_visible_in_tree() and _in_view().has_area():
		reveal(_to_reveal, true)
		_to_reveal = -1
	if is_visible_in_tree() and not _drawn.encloses(_in_view()):
		queue_redraw()


## The part of the control that nothing above it cuts off.
func _in_view() -> Rect2:
	var view := get_global_rect()
	var above := get_parent() as Control
	while above != null and not above.is_set_as_top_level():
		if above.clip_contents:
			view = view.intersection(above.get_global_rect())
		above = above.get_parent() as Control
	return Rect2(view.position - get_global_rect().position, view.size)


func _draw() -> void:
	_drawn = _in_view()
	for i in _rects.size():
		if _rects[i].intersects(_drawn):
			_draw_item(i, _rects[i])
	if has_focus(true) and not _rects.is_empty():
		draw_style_box(get_theme_stylebox(&"focus", &"Button"), _rects[maxi(chosen, 0)])
