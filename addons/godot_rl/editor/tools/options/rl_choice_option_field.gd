@tool
class_name RLChoiceOptionField
extends RLToolOptionField
## One of what can be chosen now (a layer of the model, a value of an enum), or none when the option may have no value.

const RLCandidateButton := preload("res://addons/godot_rl/editor/tools/page/candidate_button.gd")

var button: RLCandidateButton


func control_name() -> StringName:
	return &"choice"


func build(option: RLToolOption) -> Control:
	button = RLCandidateButton.new(option.is_optional, option.help)
	button.picked.connect(func(key: Variant) -> void: edited.emit(key, RLEditQueue.RLPace.NOW))
	return button


func show(option: RLToolOption) -> void:
	button.show_candidates(option.candidates, option.value)


func set_enabled(enabled: bool) -> void:
	button.disabled = not enabled


func is_editing() -> bool:
	return button.get_popup().visible
