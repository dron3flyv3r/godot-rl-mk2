@tool
extends LineEdit
## A line of text for an option, which says what is typed at two paces: a pause after the last letter, and at once on Enter or when the
## field is left. Preloaded, no class_name.

const RLEditQueue := preload("res://addons/godot_rl/editor/tools/edit_queue.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

signal edited(value: Variant, pace: RLEditQueue.RLPace)

const WIDTH_EM := 10.0

## An empty text is no value.
var _is_optional: bool
var _is_typed := false


func _init(is_optional: bool, help := "") -> void:
	_is_optional = is_optional
	tooltip_text = help
	text_changed.connect(func(_text: String) -> void:
		_is_typed = true
		_say(RLEditQueue.RLPace.PAUSE))
	text_submitted.connect(func(_text: String) -> void: commit())
	focus_exited.connect(commit)


func show_value(value: Variant) -> void:
	var shown: String = value if value != null else ""
	if text != shown:
		text = shown


## Whether the user is typing: from the first letter until Enter or until the field is left.
func is_being_typed() -> bool:
	return _is_typed


## Takes what is typed; nothing when nothing was.
func commit() -> void:
	if _is_typed:
		_is_typed = false
		_say(RLEditQueue.RLPace.NOW)


func _say(pace: RLEditQueue.RLPace) -> void:
	var value: Variant = text
	if _is_optional and text.is_empty():
		value = null
	edited.emit(value, pace)


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		custom_minimum_size.x = RLTheme.font_size(self) * WIDTH_EM
