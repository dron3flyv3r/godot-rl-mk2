@tool
extends LineEdit
## A number typed as text and shown in its shortest form, to the seven digits a single-precision setting holds: 1.1 reads
## "1.1", 1e-5 reads "0.00001", a C# float's 0.0000099999997 reads "0.00001". It is for a number with no step of its own,
## which a SpinBox would show with sixteen decimals of float noise. Enter or leaving the field takes what was typed (a
## sum such as 2*0.25 too); text that is no number shows the value again. The up and down keys, the mouse wheel over the
## focused field and the editor's spin arrows at its right move it by arrow_step: a tenth of the starting value's power
## of ten (0.0003 moves by 0.00001). A value set from outside is held to the digits shown, so `value` is what the user
## reads. min_value and max_value limit it unless allow_greater or allow_lesser. A setting that may have no value shows an
## empty field (show_empty()); with allows_empty the user can empty it too.
## Preloaded, no class_name.

signal value_changed(value: float)
## The user cleared the field, which allows_empty.
signal emptied()

const SINGLE_DIGITS := 7
## The arrows of a field that starts at 0 move it by this.
const ZERO_ARROW_STEP := 0.001

var min_value := -INF
var max_value := INF
var allow_greater := false
var allow_lesser := false
var allows_empty := false
var arrow_step: float
## Setting it as a user would: limited, shown, and announced when it changes.
var value: float:
	get:
		return _value
	set(next):
		_change(next)

var _value := 0.0
var _is_empty := false


func _init(start := 0.0) -> void:
	_value = shown_number(start)
	arrow_step = step_for(_value)
	_show()
	text_submitted.connect(func(_typed: String) -> void: commit())
	focus_exited.connect(commit)


## Shows `next` (limited, to the digits shown) without announcing it.
func set_value_no_signal(next: float) -> void:
	_is_empty = false
	_value = _limited(shown_number(next))
	_show()


## Shows no value, without announcing it.
func show_empty() -> void:
	_is_empty = true
	_show()


## Whether the user typed something that was not taken yet.
func is_being_typed() -> bool:
	return has_focus() and text != _shown_text()


## Takes the typed text as the value; text that is no number shows the value again.
func commit() -> void:
	if text == _shown_text():
		return
	if allows_empty and text.strip_edges().is_empty():
		show_empty()
		emptied.emit()
		return
	var typed: Variant = parse(text)
	if typed == null:
		_show()
		return
	_change(typed)


## Moves the value by `steps` arrow steps (what is typed is taken first).
func step_by(steps: int) -> void:
	commit()
	_change(_value + steps * arrow_step)


## `number` to the digits a single-precision setting holds, in its shortest form ("1.1", "0.00001", "3").
static func text_of(number: float) -> String:
	return String.num(shown_number(number)).trim_suffix(".0")


## `number` rounded to SINGLE_DIGITS significant digits, so a C# float's 1e-5 (0.0000099999997) is 1e-5 again.
static func shown_number(number: float) -> float:
	if number == 0.0 or not is_finite(number):
		return number
	var decimals := SINGLE_DIGITS - 1 - _power_of_ten(number)
	return String.num(number, maxi(decimals, 0)).to_float()


## A tenth of `number`'s power of ten (0.0003 gives 0.00001, 1e-5 gives 1e-6); ZERO_ARROW_STEP for 0.
static func step_for(number: float) -> float:
	if number == 0.0 or not is_finite(number):
		return ZERO_ARROW_STEP
	return pow(10.0, _power_of_ten(number) - 1.0)


## The number `typed` reads as (a plain number or a sum of numbers), or null when it is none.
static func parse(typed: String) -> Variant:
	var stripped := typed.strip_edges()
	if stripped.is_valid_float():
		return stripped.to_float()
	var expression := Expression.new()
	if stripped.is_empty() or expression.parse(stripped) != OK:
		return null
	var result: Variant = expression.execute([], null, false)
	if expression.has_execute_failed() or not (result is float or result is int):
		return null
	return float(result)


static func _power_of_ten(number: float) -> int:
	return int(floorf(log(absf(number)) / log(10.0)))


func _change(next: float) -> void:
	var limited := _limited(next)
	if limited == _value and not _is_empty:
		_show()
		return
	_is_empty = false
	_value = limited
	_show()
	value_changed.emit(_value)


func _limited(next: float) -> float:
	if not allow_greater:
		next = minf(next, max_value)
	if not allow_lesser:
		next = maxf(next, min_value)
	return next


func _show() -> void:
	var shown := _shown_text()
	if text != shown:
		text = shown


func _shown_text() -> String:
	return "" if _is_empty else text_of(_value)


func _gui_input(event: InputEvent) -> void:
	var steps := _steps_of(event)
	if steps != 0:
		step_by(steps)
		accept_event()


## The arrow steps an input asks for: up/down keys and the wheel while focused, a click on the upper or lower arrow.
func _steps_of(event: InputEvent) -> int:
	var key := event as InputEventKey
	if key != null and key.pressed and has_focus():
		match key.keycode:
			KEY_UP:
				return 1
			KEY_DOWN:
				return -1
	var button := event as InputEventMouseButton
	if button == null or not button.pressed:
		return 0
	match button.button_index:
		MOUSE_BUTTON_WHEEL_UP when has_focus():
			return 1
		MOUSE_BUTTON_WHEEL_DOWN when has_focus():
			return -1
		MOUSE_BUTTON_LEFT when _on_arrows(button.position):
			return 1 if button.position.y < size.y * 0.5 else -1
	return 0


func _on_arrows(at: Vector2) -> bool:
	return arrows_rect().has_point(at)


## Where the spin arrows are drawn: the room the field keeps at its right for them.
func arrows_rect() -> Rect2:
	if right_icon == null:
		return Rect2()
	var margin := get_theme_stylebox(&"normal").get_margin(SIDE_RIGHT)
	return Rect2(size.x - margin - right_icon.get_width(), 0.0, right_icon.get_width() + margin, size.y)


func _draw() -> void:
	var area := arrows_rect()
	var up := get_theme_icon(&"up", &"SpinBox")
	var down := get_theme_icon(&"down", &"SpinBox")
	var middle := area.position.y + area.size.y * 0.5
	var left := area.position.x
	draw_texture(up, Vector2(left, middle - up.get_height()))
	draw_texture(down, Vector2(left, middle))


## The field keeps room at its right as wide as the editor's spin arrows; _draw() draws them there.
func _reserve_arrow_room() -> void:
	var width := maxi(get_theme_icon(&"up", &"SpinBox").get_width(), get_theme_icon(&"down", &"SpinBox").get_width())
	if right_icon != null and right_icon.get_width() == width:
		return
	right_icon = ImageTexture.create_from_image(Image.create_empty(maxi(width, 1), 1, false, Image.FORMAT_RGBA8))


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		_reserve_arrow_room()
