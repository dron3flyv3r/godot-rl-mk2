@tool
extends MenuButton
## A menu of candidates of which several can be ticked; it stays open while the user ticks. Its text is what is ticked, or how many.
## Preloaded, no class_name.

const RLToolCandidate := preload("res://addons/godot_rl/editor/tools/tool_candidate.gd")

signal chosen(keys: PackedStringArray)

const NONE := "None"
const ALL := "All %d"
const SOME := "%d of %d"

var _keys := PackedStringArray()


func _init() -> void:
	flat = false
	text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	alignment = HORIZONTAL_ALIGNMENT_LEFT
	icon_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	get_popup().hide_on_checkable_item_selection = false
	get_popup().index_pressed.connect(_on_pressed)


func show_candidates(candidates: Array[RLToolCandidate], keys: PackedStringArray) -> void:
	var popup := get_popup()
	var next := PackedStringArray(candidates.map(func(candidate: RLToolCandidate) -> String: return candidate.key))
	if next != _keys:
		_keys = next
		popup.clear()
		for candidate in candidates:
			popup.add_check_item(candidate.label)
	for i in candidates.size():
		popup.set_item_text(i, candidates[i].label)
		popup.set_item_checked(i, keys.has(candidates[i].key))
	_update_text()


func ticked() -> PackedStringArray:
	var keys := PackedStringArray()
	for i in _keys.size():
		if get_popup().is_item_checked(i):
			keys.append(_keys[i])
	return keys


func _on_pressed(index: int) -> void:
	get_popup().toggle_item_checked(index)
	_update_text()
	chosen.emit(ticked())


func _update_text() -> void:
	var popup := get_popup()
	var labels := PackedStringArray()
	for i in popup.item_count:
		if popup.is_item_checked(i):
			labels.append(popup.get_item_text(i))
	if labels.is_empty():
		text = NONE
	elif labels.size() == 1:
		text = labels[0]
	else:
		text = ALL % labels.size() if labels.size() == popup.item_count else SOME % [labels.size(), popup.item_count]
	tooltip_text = "\n".join(labels) if not labels.is_empty() else NONE


## The arrow of a drop-down, as on the button of a single input.
func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		icon = get_theme_icon(&"arrow", &"OptionButton")
