@tool
extends HSlider
## Chooses a column of a chart: its handle stands under the middle of that column. The arrow keys, Home and End move it. Preloaded,
## no class_name.

## The user moved it. `more_may_follow`: it is being dragged or moved with a key.
signal column_picked(column: int, more_may_follow: bool)

var _is_dragging := false


func _init() -> void:
	min_value = 0.0
	step = 1.0
	scrollable = false
	visible = false
	value_changed.connect(func(_column: float) -> void: column_picked.emit(column(), true))
	drag_started.connect(func() -> void: _is_dragging = true)
	drag_ended.connect(_on_drag_ended)


func is_dragging() -> bool:
	return _is_dragging


func column() -> int:
	return roundi(value)


## Moves it to `column_` of `count` without a word.
func show_column(column_: int, count: int) -> void:
	set_block_signals(true)
	max_value = maxf(count - 1, 0.0)
	value = column_
	set_block_signals(false)
	queue_redraw()


## Places it at `top` under columns of `column_width` from `left` on.
func line_up(left: float, column_width: float, top: float, height: float) -> void:
	var handle := handle_width()
	var overhang := handle * 0.5
	size = Vector2(column_width * max_value + handle, height)
	position = Vector2(left + column_width * 0.5 - overhang, top)


func handle_width() -> float:
	return get_theme_icon(&"grabber", &"HSlider").get_width()


func _on_drag_ended(_is_changed: bool) -> void:
	_is_dragging = false
	column_picked.emit(column(), false)
