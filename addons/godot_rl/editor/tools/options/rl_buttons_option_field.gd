@tool
class_name RLButtonsOptionField
extends RLToolOptionField
## A choice ([Option(Look = OptionLook.Buttons)]) as buttons beside each other; a drop-down when there are too many for a line.

const RLToolCandidate := preload("res://addons/godot_rl/editor/tools/tool_candidate.gd")
const RLCandidateButton := preload("res://addons/godot_rl/editor/tools/page/candidate_button.gd")
const RLSegmentedControl := preload("res://addons/godot_rl/editor/ui/segmented_control.gd")

const MOST_BUTTONS := 6
## Of all labels together.
const MOST_LETTERS := 50

## The buttons; null while the drop-down is shown.
var segments: RLSegmentedControl
var menu: RLCandidateButton

var _place := HBoxContainer.new()
## What each button stands for; null for none.
var _keys := []
var _labels := PackedStringArray()
var _is_optional := false
var _is_showing := false


func control_name() -> StringName:
	return &"buttons"


func build(option: RLToolOption) -> Control:
	_is_optional = option.is_optional
	_place.tooltip_text = option.help
	menu = RLCandidateButton.new(option.is_optional, option.help)
	menu.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	menu.picked.connect(func(key: Variant) -> void: edited.emit(key, RLEditQueue.RLPace.NOW))
	_place.add_child(menu)
	return _place


func show(option: RLToolOption) -> void:
	_is_showing = true
	menu.show_candidates(option.candidates, option.value)
	_list(option.candidates)
	if segments != null:
		segments.select(_keys.find(option.value))
	menu.visible = segments == null
	_is_showing = false


func set_enabled(enabled: bool) -> void:
	menu.disabled = not enabled
	for i in _keys.size() if segments != null else 0:
		segments.set_option_disabled(i, not enabled)


func is_editing() -> bool:
	return menu.get_popup().visible


## Makes the buttons again when there are others to show.
func _list(candidates: Array[RLToolCandidate]) -> void:
	var keys := [null] if _is_optional else []
	var labels := PackedStringArray([RLCandidateButton.NONE] if _is_optional else [])
	for candidate in candidates:
		keys.append(candidate.key)
		labels.append(candidate.label)
	if keys == _keys and labels == _labels:
		return
	_keys = keys
	_labels = labels
	if segments != null:
		_place.remove_child(segments)
		segments.queue_free()
		segments = null
	if keys.is_empty() or keys.size() > MOST_BUTTONS or "".join(labels).length() > MOST_LETTERS:
		return
	segments = RLSegmentedControl.new()
	for label in labels:
		segments.add_option(label)
	segments.selected_changed.connect(func(index: int) -> void:
		if not _is_showing:
			edited.emit(_keys[index], RLEditQueue.RLPace.NOW))
	_place.add_child(segments)
